using EventTicket.Application.Common;
using EventTicket.Application.Dtos;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Tests.Setup;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Tests.Services;

public class SeatTests(TestApp app) : AppTest(app)
{
    [Fact]
    public async Task Only_one_of_many_buyers_gets_the_same_seat()
    {
        const int buyers = 12;
        var ev = await CreateSeatedEventAsync();
        var seat = ev.Vip[0];
        var users = new List<string>();
        for (var i = 0; i < buyers; i++)
        {
            users.Add((await CreateUserAsync()).Id);
        }

        var results = await AtOnce(buyers, async i =>
        {
            var held = await HoldAsync(users[i], ev, seat);
            var bought = await BuySeatsAsync(users[i], ev, seat);
            return (Held: held.Succeeded, Bought: bought.Succeeded);
        });

        Assert.Single(results, r => r.Held);
        Assert.Single(results, r => r.Bought);
        Assert.All(results, r => Assert.Equal(r.Held, r.Bought));
        Assert.Equal((1, 1), (await PaidTicketsAsync(ev.Event), await SoldCountAsync(ev.Event)));
        Assert.Equal([seat], (await StateAsync(ev)).Sold);
    }

    [Fact]
    public async Task Buying_the_same_seat_twice_at_once_creates_one_order()
    {
        var ev = await CreateSeatedEventAsync();
        var user = (await CreateUserAsync()).Id;
        await HoldAllAsync(user, ev, ev.Vip[0], ev.Vip[1]);

        var results = await AtOnce(6, _ => BuySeatsAsync(user, ev, ev.Vip[0], ev.Vip[1]));

        Assert.Single(results, r => r.Succeeded);
        Assert.Equal(2, await PaidTicketsAsync(ev.Event));
    }

    [Fact]
    public async Task The_database_refuses_to_sell_a_seat_twice_for_the_same_event()
    {
        var ev = await CreateSeatedEventAsync();
        var user = (await CreateUserAsync()).Id;
        await BuyAsync(user, ev, ev.Vip[0]);

        // Goes around all checks of the services.
        await Assert.ThrowsAsync<DbUpdateException>(() => Db(db =>
        {
            db.Orders.Add(new Order
            {
                UserId = user,
                Status = OrderStatus.Paid,
                Tickets =
                [
                    new Ticket
                    {
                        TicketTypeId = ev.VipTypeId, Code = $"{Guid.NewGuid():N}",
                        SoldSeat = new SoldSeat { EventId = ev.Id, SeatId = ev.Vip[0] }
                    }
                ]
            });
            return db.SaveChangesAsync();
        }));

        Assert.Equal(1, await PaidTicketsAsync(ev.Event));
    }

    [Fact]
    public async Task A_hold_lasts_10_minutes_and_an_expired_one_is_ignored_at_once()
    {
        var ev = await CreateSeatedEventAsync();
        var (first, second) = ((await CreateUserAsync()).Id, (await CreateUserAsync()).Id);
        var seat = ev.Standard[0];

        var held = Assert.Single((await HoldAsync(first, ev, seat)).Value!);
        Assert.InRange(held.SecondsLeft, 590, 600);
        Assert.Equal(("Parterre, row 2, seat 1", "Standard", 20m), (held.Name, held.TicketTypeName, held.Price));
        Assert.False((await HoldAsync(second, ev, seat)).Succeeded);

        await ExpireAsync(ev);

        Assert.Empty((await StateAsync(ev)).Held);
        Assert.Empty((await Call((ISeatService s) => s.GetMapAsync(ev.Id, first)))!.Selected);
        Assert.False((await BuySeatsAsync(first, ev, seat)).Succeeded);
        Assert.True((await HoldAsync(second, ev, seat)).Succeeded);
        Assert.True((await BuySeatsAsync(second, ev, seat)).Succeeded);
    }

    [Fact]
    public async Task Selecting_a_seat_again_does_not_give_more_time()
    {
        var ev = await CreateSeatedEventAsync();
        var user = (await CreateUserAsync()).Id;
        await HoldAllAsync(user, ev, ev.Vip[0]);
        await Db(db => db.SeatHolds.Where(h => h.EventId == ev.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(h => h.ExpiresAt, DateTime.UtcNow.AddMinutes(2))));

        Assert.InRange((await HoldAsync(user, ev, ev.Vip[0])).Value!.Single().SecondsLeft, 100, 120);
    }

    [Fact]
    public async Task The_cleanup_deletes_only_expired_holds()
    {
        var ev = await CreateSeatedEventAsync();
        var user = (await CreateUserAsync()).Id;
        await HoldAllAsync(user, ev, ev.Vip[0]);
        await ExpireAsync(ev);
        await HoldAllAsync(user, ev, ev.Vip[1]);

        await Call((ISeatService s) => s.RemoveExpiredAsync());

        Assert.Equal([ev.Vip[1]], await Db(db => db.SeatHolds.Where(h => h.EventId == ev.Id).Select(h => h.SeatId).ToListAsync()));
    }

    [Fact]
    public async Task A_user_can_hold_10_seats_for_all_events_together()
    {
        var (ev, other) = (await CreateSeatedEventAsync(), await CreateSeatedEventAsync());
        var user = (await CreateUserAsync()).Id;
        (SeatedEvent Event, int Seat)[] seats =
            [.. ev.Vip.Concat(ev.Standard).Select(s => (ev, s)), .. other.Vip.Select(s => (other, s))];

        // At the same moment, so the limit must also work for requests that do not see each other.
        var results = await AtOnce(seats.Length, i => HoldAsync(user, seats[i].Event, seats[i].Seat));

        Assert.Equal(SeatRules.MaxHeldSeats, results.Count(r => r.Succeeded));
        Assert.Equal(SeatRules.MaxHeldSeats, await Db(db => db.SeatHolds.CountAsync(h => h.UserId == user)));

        // Giving one back makes room for another one.
        var held = await Db(db => db.SeatHolds.FirstAsync(h => h.UserId == user));
        await Call((ISeatService s) => s.ReleaseAsync(user, held.EventId, held.SeatId));
        Assert.True((await HoldAsync(user, held.EventId == ev.Id ? ev : other, held.SeatId)).Succeeded);
    }

    [Fact]
    public async Task A_refund_frees_the_seat_and_the_old_ticket_keeps_its_name()
    {
        var ev = await CreateSeatedEventAsync();
        var (first, second) = ((await CreateUserAsync()).Id, (await CreateUserAsync()).Id);
        var order = await BuyAsync(first, ev, ev.Vip[2]);
        Assert.False((await HoldAsync(second, ev, ev.Vip[2])).Succeeded);

        Assert.True((await Call((IAdminOrderService s) => s.RefundAsync(order.OrderId))).Succeeded);

        Assert.Empty((await StateAsync(ev)).Sold);
        await BuyAsync(second, ev, ev.Vip[2]);
        var ticket = await Db(db => db.Tickets.SingleAsync(t => t.OrderId == order.OrderId));
        Assert.Equal(("Parterre", "1", 3), (ticket.SeatSection, ticket.SeatRow, ticket.SeatNumber));
    }

    [Fact]
    public async Task Cancelling_the_event_frees_its_seats()
    {
        var ev = await CreateSeatedEventAsync();
        await BuyAsync((await CreateUserAsync()).Id, ev, ev.Vip[0]);

        Assert.True((await Call((IEventCancellationService s) => s.CancelAsync(ev.Id, ev.Event.ManagerId))).Succeeded);

        Assert.False(await Db(db => db.SoldSeats.AnyAsync(s => s.EventId == ev.Id)));
        Assert.True((await HoldAsync((await CreateUserAsync()).Id, ev, ev.Vip[1])).IsNotFound);
    }

    [Fact]
    public async Task One_order_can_have_seats_of_several_ticket_types_and_a_code_for_one_of_them()
    {
        var ev = await CreateSeatedEventAsync();
        var user = (await CreateUserAsync()).Id;
        var seats = new[] { ev.Vip[0], ev.Standard[0], ev.Standard[1] };
        await CreateCodeAsync(ev.Event, "ALL");
        await CreateCodeAsync(ev.Event, "VIP", c => c.TicketTypeId = ev.VipTypeId);
        await HoldAllAsync(user, ev, seats);

        Assert.Equal(new OrderPrice(90, 22.5m, 67.5m), (await PriceAsync("all")).Value);
        Assert.Equal(new OrderPrice(90, 12.5m, 77.5m), (await PriceAsync("vip")).Value);

        var order = (await Call((IOrderService s) => s.BuySeatsAsync(user, ev.Id, seats, "vip"))).Value!;

        Assert.Equal((77.5m, 12.5m), (order.TotalPrice, order.DiscountAmount));
        var tickets = await Db(db => db.Tickets.Where(t => t.OrderId == order.OrderId).OrderBy(t => t.Id).ToListAsync());
        Assert.Equal([(50m, 12.5m), (20m, 0m), (20m, 0m)], tickets.Select(t => (t.UnitPrice, t.DiscountAmount)));
        Assert.Equal([1, 2], await Db(db => db.TicketTypes.Where(t => t.EventId == ev.Id)
            .OrderByDescending(t => t.Price).Select(t => t.SoldCount).ToListAsync()));

        Task<OperationResult<OrderPrice>> PriceAsync(string code) =>
            Call((IOrderService s) => s.GetSeatPriceAsync(user, ev.Id, seats, code));
    }

    [Theory]
    [InlineData(0.1, new[] { 10.0, 10, 10 }, new[] { 0.04, 0.03, 0.03 })]
    [InlineData(99, new[] { 10.0, 100 }, new[] { 9, 90.0 })]
    [InlineData(5, new[] { 0.0, 50 }, new[] { 0, 5.0 })]
    [InlineData(0, new[] { 0.0, 0 }, new[] { 0.0, 0 })]
    public void Discounts_are_divided_in_proportion_to_the_prices(double discount, double[] prices, double[] expected) =>
        Assert.Equal(
            expected.Select(p => (decimal)p),
            Discounts.Split((decimal)discount, prices.Select(p => (decimal)p).ToList()));

    [Fact]
    public async Task Seats_can_only_be_bought_while_the_user_holds_all_of_them()
    {
        var ev = await CreateSeatedEventAsync();
        var (user, other) = ((await CreateUserAsync()).Id, (await CreateUserAsync()).Id);
        await HoldAllAsync(user, ev, ev.Vip[0]);
        await HoldAllAsync(other, ev, ev.Vip[1]);

        Assert.False((await BuySeatsAsync(user, ev, ev.Vip[0], ev.Vip[1])).Succeeded);
        Assert.False((await BuySeatsAsync(user, ev, ev.Vip[0], ev.Vip[2])).Succeeded);
        Assert.False((await BuySeatsAsync(user, ev)).Succeeded);
        Assert.Equal(0, await SoldCountAsync(ev.Event));

        // The failed attempts did not take the seat away.
        Assert.True((await BuySeatsAsync(user, ev, ev.Vip[0])).Succeeded);
    }

    [Fact]
    public async Task Users_without_a_confirmed_email_address_cannot_hold_or_buy_seats()
    {
        var ev = await CreateSeatedEventAsync();
        var user = (await CreateUserAsync(confirmed: false)).Id;

        Assert.True((await HoldAsync(user, ev, ev.Vip[0])).IsForbidden);
        Assert.True((await BuySeatsAsync(user, ev, ev.Vip[0])).IsForbidden);
    }

    [Fact]
    public async Task Tickets_with_reserved_seating_are_not_sold_without_a_seat()
    {
        var ev = await CreateSeatedEventAsync();

        Assert.False((await TryBuyAsync((await CreateUserAsync()).Id, ev.Event)).Succeeded);
        Assert.Equal(0, await SoldCountAsync(ev.Event));
    }

    [Fact]
    public async Task Rows_off_sale_and_seats_of_other_events_cannot_be_held()
    {
        var (ev, other) = (await CreateSeatedEventAsync(), await CreateSeatedEventAsync());
        var user = (await CreateUserAsync()).Id;
        await HoldAllAsync(user, ev, ev.Vip[0]);

        Assert.True((await AssignAsync(ev, ev.VipRowId, null)).Succeeded);

        Assert.True((await HoldAsync(user, ev, ev.Vip[1])).IsNotFound);
        Assert.True((await HoldAsync(user, ev, other.Vip[0])).IsNotFound);
        Assert.False((await BuySeatsAsync(user, ev, ev.Vip[0])).Succeeded);
        Assert.Empty((await StateAsync(ev)).Held);
    }

    [Fact]
    public async Task Changes_never_break_sold_seats()
    {
        var ev = await CreateSeatedEventAsync();
        var venueId = ev.Event.VenueId;
        var order = await BuyAsync((await CreateUserAsync()).Id, ev, ev.Vip[3]); // Row 1, seat 4.

        // The admin cannot remove or rename the seat, but the row can get longer.
        Assert.False((await RowAsync("1", 3)).Succeeded);
        Assert.False((await RowAsync("A", 6)).Succeeded);
        Assert.False((await Call((ISeatingPlanService s) => s.DeleteRowAsync(venueId, ev.VipRowId))).Succeeded);
        Assert.False((await Call((ISeatingPlanService s) => s.RenameSectionAsync(venueId, ev.SectionId, "Stalls"))).Succeeded);
        Assert.False((await Call((ISeatingPlanService s) => s.DeleteSectionAsync(venueId, ev.SectionId))).Succeeded);
        Assert.True((await RowAsync("1", 8)).Succeeded);

        // The manager cannot change its ticket type, the venue or the kind of seating.
        Assert.False((await AssignAsync(ev, ev.VipRowId, null)).Succeeded);
        Assert.False((await AssignAsync(ev, ev.VipRowId, ev.Event.TicketTypeId)).Succeeded);
        var form = (await Call((IManagerEventService s) => s.GetForEditAsync(ev.Event.ManagerId, ev.Id)))!.Form;
        form.HasReservedSeating = false;
        Assert.False((await Call((IManagerEventService s) => s.UpdateAsync(ev.Event.ManagerId, ev.Id, form, null))).Succeeded);
        Assert.Equal([ev.Vip[3]], (await StateAsync(ev)).Sold);

        // After a refund nothing is in the way any more.
        await Call((IAdminOrderService s) => s.RefundAsync(order.OrderId));
        Assert.True((await Call((ISeatingPlanService s) => s.DeleteSectionAsync(venueId, ev.SectionId))).Succeeded);

        Task<OperationResult> RowAsync(string name, int seats) => Call((ISeatingPlanService s) =>
            s.UpdateRowAsync(venueId, ev.VipRowId, new SeatRowFormViewModel { Name = name, SeatCount = seats }));
    }

    private Task<OperationResult<IReadOnlyList<SelectedSeatViewModel>>> HoldAsync(string userId, SeatedEvent ev, int seatId) =>
        Call((ISeatService s) => s.HoldAsync(userId, ev.Id, seatId));

    private async Task<OrderConfirmationDto> BuyAsync(string userId, SeatedEvent ev, params int[] seatIds)
    {
        await HoldAllAsync(userId, ev, seatIds);
        var result = await BuySeatsAsync(userId, ev, seatIds);
        Assert.True(result.Succeeded, string.Join(" ", result.Errors));
        return result.Value!;
    }

    private async Task HoldAllAsync(string userId, SeatedEvent ev, params int[] seatIds)
    {
        foreach (var seatId in seatIds)
        {
            var result = await HoldAsync(userId, ev, seatId);
            Assert.True(result.Succeeded, string.Join(" ", result.Errors));
        }
    }

    private Task<OperationResult<OrderConfirmationDto>> BuySeatsAsync(string userId, SeatedEvent ev, params int[] seatIds) =>
        Call((IOrderService s) => s.BuySeatsAsync(userId, ev.Id, seatIds));

    private Task<OperationResult> AssignAsync(SeatedEvent ev, int rowId, int? typeId) =>
        Call((IEventSeatingService s) =>
            s.AssignAsync(ev.Event.ManagerId, ev.Id, new Dictionary<int, int?> { [rowId] = typeId }));

    private async Task<EventSeatsDto> StateAsync(SeatedEvent ev) =>
        (await Call((IRealtimeDataService s) => s.GetAvailabilityAsync(ev.Id)))!.Seats!;

    private Task<int> ExpireAsync(SeatedEvent ev) =>
        Db(db => db.SeatHolds.Where(h => h.EventId == ev.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(h => h.ExpiresAt, DateTime.UtcNow.AddSeconds(-1))));
}

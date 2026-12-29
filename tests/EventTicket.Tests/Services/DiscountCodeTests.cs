using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Tests.Setup;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Tests.Services;

public class DiscountCodeTests(TestApp app) : AppTest(app)
{
    [Theory]
    [InlineData(DiscountType.Percentage, 25, 3, 15)]
    [InlineData(DiscountType.Percentage, 33.33, 1, 6.67)]
    [InlineData(DiscountType.Percentage, 100, 2, 40)]
    [InlineData(DiscountType.FixedAmount, 10, 3, 10)] // Off the order, not off every ticket.
    [InlineData(DiscountType.FixedAmount, 500, 2, 40)] // Never below 0.
    public async Task A_code_lowers_the_price_that_is_shown_paid_and_stored(
        DiscountType type, double value, int quantity, double expected)
    {
        var ev = await CreateEventAsync();
        var codeId = await CreateCodeAsync(ev, "SAVE", d => (d.Type, d.Value) = (type, (decimal)value));
        var user = await CreateUserAsync();
        var (subtotal, discount) = (20m * quantity, (decimal)expected);

        var shown = await Call((IOrderService s) => s.GetPriceAsync(ev.Id, ev.TicketTypeId, quantity, " save "));
        Assert.Equal(new OrderPrice(subtotal, discount, subtotal - discount), shown.Value);
        Assert.Equal(0, await UsedCountAsync(codeId));

        var order = await BuyAsync(user.Id, ev, quantity, "Save");

        Assert.Equal((subtotal - discount, discount), (order.TotalPrice, order.DiscountAmount));
        Assert.Equal(1, await UsedCountAsync(codeId));

        var tickets = await Db(db => db.Tickets.AsNoTracking().Where(t => t.OrderId == order.OrderId).ToListAsync());
        Assert.Equal(quantity, tickets.Count);
        Assert.Equal(discount, tickets.Sum(t => t.DiscountAmount));
        Assert.All(tickets, t => Assert.Equal(20, t.UnitPrice));
        Assert.All(tickets, t => Assert.InRange(t.DiscountAmount, 0, t.UnitPrice));
    }

    [Theory]
    [InlineData("expired", "has expired")]
    [InlineData("early", "not valid yet")]
    [InlineData("inactive", "no longer active")]
    [InlineData("used up", "used up")]
    [InlineData("other type", "not valid for this ticket type")]
    public async Task A_code_that_cannot_be_used_stops_the_purchase(string problem, string message)
    {
        var ev = await CreateEventAsync();
        var otherTypeId = await AddTicketTypeAsync(ev, "VIP", 50);
        var codeId = await CreateCodeAsync(ev, "SAVE", d =>
        {
            switch (problem)
            {
                case "expired": d.ValidUntil = DateTime.UtcNow.AddMinutes(-1); break;
                case "early": d.ValidFrom = DateTime.UtcNow.AddHours(1); break;
                case "inactive": d.IsActive = false; break;
                case "used up": (d.MaxUses, d.UsedCount) = (3, 3); break;
                case "other type": d.TicketTypeId = otherTypeId; break;
            }
        });
        var used = await UsedCountAsync(codeId);

        await AssertRefusedAsync(ev, "SAVE", message);

        Assert.Equal(used, await UsedCountAsync(codeId));
    }

    [Fact]
    public async Task A_code_works_only_for_its_own_event()
    {
        var ev = await CreateEventAsync();
        var other = await CreateEventAsync();
        await CreateCodeAsync(other);

        await AssertRefusedAsync(ev, "SAVE", "not valid for this event");
        await AssertRefusedAsync(ev, "UNKNOWN", "not valid for this event");
    }

    [Fact]
    public async Task A_code_for_one_ticket_type_works_for_that_type()
    {
        var ev = await CreateEventAsync();
        await CreateCodeAsync(ev, change: d => d.TicketTypeId = ev.TicketTypeId);

        Assert.Equal(15, (await BuyAsync((await CreateUserAsync()).Id, ev, 1, "SAVE")).TotalPrice);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public async Task Without_a_code_the_full_price_is_paid(string? code)
    {
        var ev = await CreateEventAsync();

        var order = await BuyAsync((await CreateUserAsync()).Id, ev, 2, code);

        Assert.Equal((40, 0), (order.TotalPrice, order.DiscountAmount));
        Assert.Null(await Db(db => db.Orders.Where(o => o.Id == order.OrderId).Select(o => o.DiscountCodeId).SingleAsync()));
    }

    [Fact]
    public async Task The_last_use_goes_to_only_one_of_many_simultaneous_buyers()
    {
        var ev = await CreateEventAsync();
        var codeId = await CreateCodeAsync(ev, change: d => (d.MaxUses, d.UsedCount) = (5, 4));
        var user = await CreateUserAsync();

        var results = await AtOnce(8, _ => TryBuyAsync(user.Id, ev, 2, "SAVE"));

        Assert.Single(results, r => r.Succeeded);
        Assert.All(results.Where(r => !r.Succeeded), r => Assert.Contains("used up", Assert.Single(r.Errors)));
        Assert.Equal(5, await UsedCountAsync(codeId));
        Assert.Equal(2, await SoldCountAsync(ev)); // The refused orders gave their seats back.
        Assert.Equal(2, await PaidTicketsAsync(ev));
    }

    [Fact]
    public async Task A_refund_gives_the_use_back_only_once()
    {
        var ev = await CreateEventAsync();
        var codeId = await CreateCodeAsync(ev, change: d => d.MaxUses = 2);
        var user = await CreateUserAsync();
        await BuyAsync(user.Id, ev, 1, "SAVE");
        var order = await BuyAsync(user.Id, ev, 3, "SAVE");
        Assert.False((await TryBuyAsync(user.Id, ev, 1, "SAVE")).Succeeded);

        await AtOnce(4, _ => Call((IAdminOrderService s) => s.RefundAsync(order.OrderId)));

        Assert.Equal(1, await UsedCountAsync(codeId));
        await BuyAsync(user.Id, ev, 1, "SAVE");
        Assert.Equal(2, await UsedCountAsync(codeId));
    }

    [Fact]
    public async Task Cancelling_an_event_gives_all_uses_back()
    {
        var ev = await CreateEventAsync();
        var codeId = await CreateCodeAsync(ev);
        var user = await CreateUserAsync();
        await BuyAsync(user.Id, ev, 2, "SAVE");
        await BuyAsync(user.Id, ev, 1, "SAVE");

        await Call((IEventCancellationService s) => s.CancelAsync(ev.Id, ev.ManagerId));

        Assert.Equal(0, await UsedCountAsync(codeId));
    }

    [Fact]
    public async Task Revenue_is_what_buyers_paid_even_after_a_price_change()
    {
        var ev = await CreateEventAsync();
        await CreateCodeAsync(ev);
        var user = await CreateUserAsync();
        var before = await Call((IAdminDashboardService s) => s.GetDashboardAsync());
        await BuyAsync(user.Id, ev, 2); // 40
        await BuyAsync(user.Id, ev, 2, "SAVE"); // 30
        var refunded = await BuyAsync(user.Id, ev, 1, "SAVE"); // 15
        await Db(db => db.TicketTypes.Where(t => t.Id == ev.TicketTypeId)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.Price, 999)));

        await AssertRevenueAsync(85);
        await Call((IAdminOrderService s) => s.RefundAsync(refunded.OrderId));
        await AssertRevenueAsync(70);

        var code = Assert.Single((await Call((IDiscountCodeService s) => s.GetForEventAsync(ev.ManagerId, ev.Id)))!.Codes);
        Assert.Equal((1, 10), (code.UsedCount, code.TotalDiscount));

        var myTickets = await Call((ITicketService s) => s.GetMyTicketsAsync(user.Id));
        Assert.Equal([15, 15, 20, 20], Assert.Single(myTickets.ValidTickets).Tickets.Select(t => t.PaidPrice).Order());
        Assert.Equal(15, Assert.Single(Assert.Single(myTickets.InvalidTickets).Lines).PaidPrice);

        var details = await Call((IAdminOrderService s) => s.GetDetailsAsync(refunded.OrderId));
        Assert.Equal(("SAVE", 5, 15), (details!.DiscountCode, details.Discount, details.TotalPrice));

        async Task AssertRevenueAsync(decimal expected)
        {
            Assert.Equal(expected, (await Call((ISalesService s) => s.GetEventSalesAsync(ev.ManagerId, ev.Id, 1)))!.Revenue);
            Assert.Equal(expected, (await Call((IAdminEventService s) => s.GetDetailsAsync(ev.Id)))!.Revenue);
            Assert.Equal(expected, (await Call((IManagerEventService s) => s.GetDashboardAsync(ev.ManagerId))).Revenue);

            var admin = await Call((IAdminDashboardService s) => s.GetDashboardAsync());
            Assert.Equal(expected, admin.Revenue - before.Revenue);
            Assert.Equal(expected, admin.DailySales[^1].Revenue - before.DailySales[^1].Revenue);
        }
    }

    [Fact]
    public async Task Codes_are_unique_per_event_in_any_case()
    {
        var ev = await CreateEventAsync();
        var other = await CreateEventAsync();

        Assert.True((await CreateAsync(ev, Form("summer"))).Succeeded);
        Assert.False((await CreateAsync(ev, Form("SUMMER"))).Succeeded);
        Assert.True((await CreateAsync(other, Form("Summer"))).Succeeded);

        var results = await AtOnce(4, _ => CreateAsync(ev, Form("winter")));
        Assert.Single(results, r => r.Succeeded);
    }

    [Fact]
    public async Task A_used_code_keeps_its_name_and_its_uses()
    {
        var ev = await CreateEventAsync();
        var codeId = await CreateCodeAsync(ev);
        var user = await CreateUserAsync();
        var order = await BuyAsync(user.Id, ev, 1, "SAVE");
        await BuyAsync(user.Id, ev, 1, "SAVE");

        Assert.Contains("renamed", Assert.Single((await UpdateAsync(Form("OTHER"))).Errors));
        Assert.Contains("cannot be lower", Assert.Single((await UpdateAsync(Form("SAVE", maxUses: 1))).Errors));
        Assert.True((await UpdateAsync(Form("SAVE", maxUses: 2, value: 50))).Succeeded);

        // Old orders keep their discount.
        var details = await Call((IAdminOrderService s) => s.GetDetailsAsync(order.OrderId));
        Assert.Equal((5, 15), (details!.Discount, details.TotalPrice));

        Task<OperationResult> UpdateAsync(DiscountCodeFormViewModel form) =>
            Call((IDiscountCodeService s) => s.UpdateAsync(ev.ManagerId, codeId, form));
    }

    [Fact]
    public async Task A_ticket_type_must_belong_to_the_event_and_cannot_be_deleted_while_a_code_needs_it()
    {
        var ev = await CreateEventAsync();
        var other = await CreateEventAsync();

        Assert.False((await CreateAsync(ev, Form("SAVE", ticketTypeId: other.TicketTypeId))).Succeeded);
        Assert.True((await CreateAsync(ev, Form("SAVE", ticketTypeId: ev.TicketTypeId))).Succeeded);

        var deleted = await Call((IManagerTicketTypeService s) => s.DeleteAsync(ev.ManagerId, ev.TicketTypeId));
        Assert.Contains("discount code", Assert.Single(deleted.Errors));
    }

    [Fact]
    public async Task Codes_of_a_cancelled_event_cannot_be_changed()
    {
        var ev = await CreateEventAsync(status: EventStatus.Cancelled);
        var codeId = await CreateCodeAsync(ev);

        Assert.False((await CreateAsync(ev, Form("NEW"))).Succeeded);
        Assert.False((await Call((IDiscountCodeService s) => s.UpdateAsync(ev.ManagerId, codeId, Form("SAVE")))).Succeeded);
        Assert.False((await Call((IDiscountCodeService s) => s.SetActiveAsync(ev.ManagerId, codeId, false))).Succeeded);
    }

    private async Task AssertRefusedAsync(TestEvent ev, string code, string message)
    {
        var shown = await Call((IOrderService s) => s.GetPriceAsync(ev.Id, ev.TicketTypeId, 1, code));
        var bought = await TryBuyAsync((await CreateUserAsync()).Id, ev, 1, code);

        Assert.Contains(message, Assert.Single(shown.Errors));
        Assert.Contains(message, Assert.Single(bought.Errors));
        Assert.Equal(0, await SoldCountAsync(ev));
        Assert.Equal(0, await PaidTicketsAsync(ev));
    }

    private Task<int> AddTicketTypeAsync(TestEvent ev, string name, decimal price) =>
        Db(async db =>
        {
            var type = new TicketType { EventId = ev.Id, Name = name, Price = price, Quantity = 10 };
            db.TicketTypes.Add(type);
            await db.SaveChangesAsync();
            return type.Id;
        });

    private Task<OperationResult> CreateAsync(TestEvent ev, DiscountCodeFormViewModel form) =>
        Call((IDiscountCodeService s) => s.CreateAsync(ev.ManagerId, ev.Id, form));

    private static DiscountCodeFormViewModel Form(
        string code, int maxUses = 10, decimal value = 10, int? ticketTypeId = null) => new()
    {
        Code = code,
        Type = DiscountType.Percentage,
        Value = value,
        MaxUses = maxUses,
        ValidFrom = DateTime.UtcNow.AddDays(-1),
        ValidUntil = DateTime.UtcNow.AddDays(10),
        TicketTypeId = ticketTypeId
    };
}

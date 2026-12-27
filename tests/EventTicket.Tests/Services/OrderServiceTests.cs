using EventTicket.Application.Interfaces;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Tests.Setup;

namespace EventTicket.Tests.Services;

public class OrderServiceTests(TestApp app) : AppTest(app)
{
    [Fact]
    public async Task Buying_creates_a_paid_order_with_unique_tickets()
    {
        var ev = await CreateEventAsync();
        var user = await CreateUserAsync();

        var order = await BuyAsync(user.Id, ev, 3);

        Assert.Equal(60, order.TotalPrice);
        Assert.Equal(3, order.TicketCodes.Distinct().Count());
        Assert.Equal(OrderStatus.Paid, await OrderStatusAsync(order.OrderId));
        Assert.Equal(3, await SoldCountAsync(ev));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(11)]
    public async Task Quantity_must_be_between_1_and_10(int quantity)
    {
        var ev = await CreateEventAsync();
        var user = await CreateUserAsync();

        var result = await TryBuyAsync(user.Id, ev, quantity);

        Assert.False(result.Succeeded);
        Assert.Equal(0, await SoldCountAsync(ev));
    }

    [Fact]
    public async Task The_largest_allowed_quantity_can_be_bought()
    {
        var ev = await CreateEventAsync();
        var user = await CreateUserAsync();

        Assert.Equal(10, (await BuyAsync(user.Id, ev, 10)).TicketCodes.Count);
    }

    [Fact]
    public async Task Cannot_buy_more_than_what_is_left()
    {
        var ev = await CreateEventAsync(quantity: 3);
        var user = await CreateUserAsync();
        await BuyAsync(user.Id, ev, 2);

        var tooMany = await TryBuyAsync(user.Id, ev, 2);
        Assert.Equal("Only 1 ticket of this type is left.", Assert.Single(tooMany.Errors));

        await BuyAsync(user.Id, ev);
        var soldOut = await TryBuyAsync(user.Id, ev);
        Assert.Contains("sold out", Assert.Single(soldOut.Errors));
        Assert.Equal(3, await SoldCountAsync(ev));
    }

    [Theory]
    [InlineData(EventStatus.Pending, 30)]
    [InlineData(EventStatus.Rejected, 30)]
    [InlineData(EventStatus.Cancelled, 30)]
    [InlineData(EventStatus.Approved, -1)]
    public async Task Only_approved_events_that_have_not_started_are_on_sale(EventStatus status, int startsInDays)
    {
        var ev = await CreateEventAsync(status: status, startsInDays: startsInDays);
        var user = await CreateUserAsync();

        var result = await TryBuyAsync(user.Id, ev);

        Assert.True(result.IsNotFound);
        Assert.Equal(0, await SoldCountAsync(ev));
    }

    [Fact]
    public async Task A_ticket_type_cannot_be_bought_through_another_event()
    {
        var ev = await CreateEventAsync();
        var other = await CreateEventAsync();
        var user = await CreateUserAsync();

        var result = await TryBuyAsync(user.Id, ev with { TicketTypeId = other.TicketTypeId });

        Assert.True(result.IsNotFound);
        Assert.Equal(0, await SoldCountAsync(other));
    }

    [Fact]
    public async Task Simultaneous_purchases_never_oversell()
    {
        var ev = await CreateEventAsync(quantity: 5);
        var user = await CreateUserAsync();

        var results = await AtOnce(12, _ => TryBuyAsync(user.Id, ev));

        Assert.Equal(5, results.Count(r => r.Succeeded));
        Assert.Equal(5, await SoldCountAsync(ev));
        Assert.Equal(5, await PaidTicketsAsync(ev));
    }

    [Fact]
    public async Task Only_paid_orders_count_as_sold()
    {
        var ev = await CreateEventAsync();
        var user = await CreateUserAsync();
        await BuyAsync(user.Id, ev, 2);

        await Db(async db =>
        {
            foreach (var status in new[] { OrderStatus.Pending, OrderStatus.Cancelled, OrderStatus.Refunded })
            {
                db.Orders.Add(new Order
                {
                    UserId = user.Id,
                    Status = status,
                    TotalPrice = 20,
                    Tickets = [new Ticket { TicketTypeId = ev.TicketTypeId, Code = Guid.NewGuid().ToString("N") }]
                });
            }

            return await db.SaveChangesAsync();
        });

        var sales = await Call((ISalesService s) => s.GetEventSalesAsync(ev.ManagerId, ev.Id, 1));
        Assert.Equal(2, sales!.TicketsSold);
        Assert.Equal(40, sales.Revenue);
        Assert.Equal(2, sales.Attendees.Count);
    }
}

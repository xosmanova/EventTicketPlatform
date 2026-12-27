using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Domain.Enums;
using EventTicket.Tests.Setup;

namespace EventTicket.Tests.Services;

public class EventCancellationTests(TestApp app) : AppTest(app)
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Cancelling_refunds_all_paid_orders_of_that_event_only(bool asManager)
    {
        var ev = await CreateEventAsync();
        var other = await CreateEventAsync();
        var user = await CreateUserAsync();
        var first = await BuyAsync(user.Id, ev, 2);
        var second = await BuyAsync(user.Id, ev);
        var untouched = await BuyAsync(user.Id, other);

        var result = await CancelAsync(ev, asManager ? ev.ManagerId : null);

        Assert.True(result.Succeeded);
        Assert.Equal(2, result.Value);
        Assert.Equal(EventStatus.Cancelled, await EventStatusAsync(ev));
        Assert.Equal(OrderStatus.Refunded, await OrderStatusAsync(first.OrderId));
        Assert.Equal(OrderStatus.Refunded, await OrderStatusAsync(second.OrderId));
        Assert.Equal(0, await SoldCountAsync(ev));
        Assert.Equal(OrderStatus.Paid, await OrderStatusAsync(untouched.OrderId));
        Assert.Equal(1, await SoldCountAsync(other));
    }

    [Fact]
    public async Task Purchases_during_a_cancellation_leave_no_paid_order()
    {
        var ev = await CreateEventAsync();
        var user = await CreateUserAsync();
        await BuyAsync(user.Id, ev);

        var purchases = AtOnce(12, _ => TryBuyAsync(user.Id, ev));
        var cancellation = await CancelAsync(ev, null);
        await purchases;

        Assert.True(cancellation.Succeeded);
        Assert.Equal(0, await PaidTicketsAsync(ev));
        Assert.Equal(0, await SoldCountAsync(ev));
    }

    [Fact]
    public async Task Cancelled_and_past_events_cannot_be_cancelled()
    {
        var ev = await CreateEventAsync();
        await CancelAsync(ev, null);
        Assert.False((await CancelAsync(ev, null)).Succeeded);

        var past = await CreateEventAsync(startsInDays: -2);
        Assert.False((await CancelAsync(past, null)).Succeeded);
        Assert.Equal(EventStatus.Approved, await EventStatusAsync(past));
    }

    private Task<OperationResult<int>> CancelAsync(TestEvent ev, string? managerId) =>
        Call((IEventCancellationService s) => s.CancelAsync(ev.Id, managerId));
}

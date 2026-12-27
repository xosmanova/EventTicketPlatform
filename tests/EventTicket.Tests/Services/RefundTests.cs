using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Enums;
using EventTicket.Tests.Setup;

namespace EventTicket.Tests.Services;

public class RefundTests(TestApp app) : AppTest(app)
{
    [Fact]
    public async Task Refund_lowers_sold_count_and_revenue_and_keeps_other_orders()
    {
        var ev = await CreateEventAsync();
        var user = await CreateUserAsync();
        var refunded = await BuyAsync(user.Id, ev, 3);
        var kept = await BuyAsync(user.Id, ev, 2);
        var before = await Call((IAdminDashboardService s) => s.GetDashboardAsync());

        Assert.True((await RefundAsync(refunded.OrderId)).Succeeded);

        Assert.Equal(OrderStatus.Refunded, await OrderStatusAsync(refunded.OrderId));
        Assert.Equal(OrderStatus.Paid, await OrderStatusAsync(kept.OrderId));

        var sales = await Call((ISalesService s) => s.GetEventSalesAsync(ev.ManagerId, ev.Id, 1));
        Assert.Equal(2, sales!.TicketsSold);
        Assert.Equal(40, sales.Revenue);

        var after = await Call((IAdminDashboardService s) => s.GetDashboardAsync());
        Assert.Equal(3, before.TicketsSold - after.TicketsSold);
        Assert.Equal(60, before.Revenue - after.Revenue);
        Assert.Equal(60, before.DailySales[^1].Revenue - after.DailySales[^1].Revenue);
    }

    [Fact]
    public async Task Refunded_tickets_stop_working_and_lose_their_code_on_My_Tickets()
    {
        var ev = await CreateEventAsync();
        var user = await CreateUserAsync();
        var order = await BuyAsync(user.Id, ev, 2);

        await RefundAsync(order.OrderId);

        var checkIn = await Call((ICheckInService s) => s.CheckInAsync(ev.ManagerId, order.TicketCodes[0]));
        Assert.Equal(CheckInStatus.NotPaid, checkIn.Status);

        var tickets = await Call((ITicketService s) => s.GetMyTicketsAsync(user.Id));
        Assert.Empty(tickets.ValidTickets);
        var line = Assert.Single(Assert.Single(tickets.InvalidTickets).Lines);
        Assert.True(line.IsRefunded);
        Assert.Equal(2, line.Count);
    }

    [Fact]
    public async Task Refunded_seats_can_be_sold_again()
    {
        var ev = await CreateEventAsync(quantity: 1);
        var user = await CreateUserAsync();
        var order = await BuyAsync(user.Id, ev);

        await RefundAsync(order.OrderId);

        await BuyAsync(user.Id, ev);
        Assert.Equal(1, await SoldCountAsync(ev));
    }

    [Fact]
    public async Task An_order_can_be_refunded_only_once()
    {
        var ev = await CreateEventAsync();
        var user = await CreateUserAsync();
        await BuyAsync(user.Id, ev, 2);
        var order = await BuyAsync(user.Id, ev, 2);

        var results = await AtOnce(6, _ => RefundAsync(order.OrderId));

        Assert.Single(results, r => r.Succeeded);
        Assert.False((await RefundAsync(order.OrderId)).Succeeded);
        Assert.Equal(2, await SoldCountAsync(ev));
    }

    [Fact]
    public async Task Refunding_an_unknown_order_is_not_found() =>
        Assert.True((await RefundAsync(int.MaxValue)).IsNotFound);

    private Task<Application.Common.OperationResult> RefundAsync(int orderId) =>
        Call((IAdminOrderService s) => s.RefundAsync(orderId));
}

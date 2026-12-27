using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Constants;
using EventTicket.Domain.Enums;
using EventTicket.Tests.Setup;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Tests.Services;

public class CheckInTests(TestApp app) : AppTest(app)
{
    [Fact]
    public async Task A_valid_ticket_is_accepted_only_once()
    {
        var (ev, code) = await SellTicketAsync();

        var first = await CheckInAsync(ev.ManagerId, $" {code} ");
        Assert.Equal(CheckInStatus.CheckedIn, first.Status);
        Assert.Equal(ev.Title, first.EventTitle);
        Assert.NotNull(first.CheckedInAt);

        Assert.Equal(CheckInStatus.AlreadyUsed, (await CheckInAsync(ev.ManagerId, code)).Status);
    }

    [Fact]
    public async Task A_ticket_scanned_at_several_doors_at_once_is_accepted_only_once()
    {
        var (ev, code) = await SellTicketAsync();

        var results = await AtOnce(6, _ => CheckInAsync(ev.ManagerId, code));

        Assert.Single(results, r => r.Status == CheckInStatus.CheckedIn);
        Assert.Equal(5, results.Count(r => r.Status == CheckInStatus.AlreadyUsed));
    }

    [Fact]
    public async Task An_unknown_code_is_refused()
    {
        var manager = await CreateUserAsync(RoleNames.Manager);

        Assert.Equal(CheckInStatus.NotFound, (await CheckInAsync(manager.Id, "unknown")).Status);
    }

    [Theory]
    [InlineData(OrderStatus.Pending)]
    [InlineData(OrderStatus.Cancelled)]
    [InlineData(OrderStatus.Refunded)]
    public async Task A_ticket_of_an_unpaid_order_is_refused(OrderStatus status)
    {
        var (ev, code) = await SellTicketAsync();
        await Db(db => db.Orders.Where(o => o.Tickets.Any(t => t.Code == code))
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, status)));

        Assert.Equal(CheckInStatus.NotPaid, (await CheckInAsync(ev.ManagerId, code)).Status);
        Assert.False(await IsCheckedInAsync(code));
    }

    [Fact]
    public async Task A_ticket_of_a_cancelled_event_is_refused_even_if_its_order_is_paid()
    {
        var (ev, code) = await SellTicketAsync();
        await Db(db => db.Events.Where(e => e.Id == ev.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.Status, EventStatus.Cancelled)));

        Assert.Equal(CheckInStatus.EventCancelled, (await CheckInAsync(ev.ManagerId, code)).Status);
        Assert.False(await IsCheckedInAsync(code));
    }

    [Fact]
    public async Task Another_managers_ticket_is_refused_without_showing_its_details()
    {
        var (ev, code) = await SellTicketAsync();
        var other = await CreateUserAsync(RoleNames.Manager);

        var result = await CheckInAsync(other.Id, code);

        Assert.Equal(CheckInStatus.OtherManagersEvent, result.Status);
        Assert.Null(result.EventTitle);
        Assert.Null(result.AttendeeName);
        Assert.Equal(CheckInStatus.CheckedIn, (await CheckInAsync(ev.ManagerId, code)).Status);
    }

    private async Task<(TestEvent Event, string Code)> SellTicketAsync()
    {
        var ev = await CreateEventAsync();
        var user = await CreateUserAsync();
        return (ev, (await BuyAsync(user.Id, ev)).TicketCodes[0]);
    }

    private Task<CheckInResultViewModel> CheckInAsync(string managerId, string code) =>
        Call((ICheckInService s) => s.CheckInAsync(managerId, code));

    private Task<bool> IsCheckedInAsync(string code) =>
        Db(db => db.Tickets.Where(t => t.Code == code).Select(t => t.IsCheckedIn).SingleAsync());
}

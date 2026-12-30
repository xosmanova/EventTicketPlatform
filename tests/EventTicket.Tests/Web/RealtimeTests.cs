using System.Net;
using EventTicket.Application.Dtos;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Constants;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Tests.Setup;
using EventTicket.Web.Realtime;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Tests.Web;

/// <summary>Live updates, received through real connections to the hubs.</summary>
public class RealtimeTests(TestApp app) : WebTest(app)
{
    private const string TicketsChanged = nameof(IEventClient.TicketsChanged);
    private const string SalesChanged = nameof(IEventClient.SalesChanged);
    private const string Notify = nameof(INotificationClient.Notify);
    private const string PendingCountChanged = nameof(INotificationClient.PendingCountChanged);

    [Fact]
    public async Task Visitors_see_the_remaining_tickets_after_purchases_refunds_and_a_cancellation()
    {
        var ev = await CreateEventAsync(quantity: 5);
        var other = await CreateEventAsync();
        var buyer = (await CreateUserAsync()).Id;
        await using var visitor = await ConnectToEventsAsync(user: null);

        AssertRemaining(5, await visitor.InvokeAsync<EventAvailabilityDto?>(nameof(EventHub.JoinEvent), ev.Id));

        // Neither purchases that are rolled back nor those of other events send anything to this page.
        Assert.False((await TryBuyAsync(buyer, ev, 6)).Succeeded);
        Assert.False((await TryBuyAsync(buyer, ev, 1, "UNKNOWN")).Succeeded);
        await BuyAsync(buyer, other);

        var order = await BuyAsync(buyer, ev, 5);
        AssertRemaining(0, await visitor.NextAsync<EventAvailabilityDto>(TicketsChanged));

        Assert.True((await Call((IAdminOrderService s) => s.RefundAsync(order.OrderId))).Succeeded);
        AssertRemaining(5, await visitor.NextAsync<EventAvailabilityDto>(TicketsChanged));

        await BuyAsync(buyer, ev, 2);
        AssertRemaining(3, await visitor.NextAsync<EventAvailabilityDto>(TicketsChanged));

        Assert.True((await Call((IEventCancellationService s) => s.CancelAsync(ev.Id, ev.ManagerId))).Succeeded);
        AssertRemaining(5, await visitor.NextAsync<EventAvailabilityDto>(TicketsChanged), isOnSale: false);

        void AssertRemaining(int expected, EventAvailabilityDto? actual, bool isOnSale = true)
        {
            Assert.NotNull(actual);
            Assert.Equal((ev.Id, isOnSale), (actual.EventId, actual.IsOnSale));
            Assert.Equal(new TicketTypeAvailabilityDto(ev.TicketTypeId, expected), Assert.Single(actual.TicketTypes));
        }
    }

    [Fact]
    public async Task Visitors_see_changes_of_the_manager_and_the_approval_that_follows()
    {
        var ev = await CreateEventAsync(quantity: 5);
        await using var visitor = await ConnectToEventsAsync(user: null);
        await visitor.InvokeAsync<EventAvailabilityDto?>(nameof(EventHub.JoinEvent), ev.Id);

        var type = new TicketTypeFormViewModel { Name = "Standard", Price = 20, Quantity = 8 };
        Assert.True((await Call((IManagerTicketTypeService s) => s.UpdateAsync(ev.ManagerId, ev.TicketTypeId, type))).Succeeded);
        Assert.Equal(8, Assert.Single((await visitor.NextAsync<EventAvailabilityDto>(TicketsChanged)).TicketTypes).Remaining);

        await SubmitAsync(ev.ManagerId, ev);
        Assert.False((await visitor.NextAsync<EventAvailabilityDto>(TicketsChanged)).IsOnSale);

        await ApproveAsync(ev.Id);
        Assert.True((await visitor.NextAsync<EventAvailabilityDto>(TicketsChanged)).IsOnSale);
    }

    [Fact]
    public async Task Seat_maps_show_held_free_and_sold_seats()
    {
        var ev = await CreateSeatedEventAsync();
        var buyer = (await CreateUserAsync()).Id;
        var seat = ev.Vip[0];
        await using var visitor = await ConnectToEventsAsync(user: null);
        AssertSeats([], [], await visitor.InvokeAsync<EventAvailabilityDto?>(nameof(EventHub.JoinEvent), ev.Id));

        await HoldAllAsync(buyer, ev, seat);
        AssertSeats([], [seat], await visitor.NextAsync<EventAvailabilityDto>(TicketsChanged));

        await Call((ISeatService s) => s.ReleaseAsync(buyer, ev.Id, seat));
        AssertSeats([], [], await visitor.NextAsync<EventAvailabilityDto>(TicketsChanged));

        var order = await BuyAsync(buyer, ev, seat);
        AssertSeats([], [seat], await visitor.NextAsync<EventAvailabilityDto>(TicketsChanged));
        AssertSeats([seat], [], await visitor.NextAsync<EventAvailabilityDto>(TicketsChanged));

        await Call((IAdminOrderService s) => s.RefundAsync(order.OrderId));
        AssertSeats([], [], await visitor.NextAsync<EventAvailabilityDto>(TicketsChanged));

        // The cleanup also tells the open pages.
        await HoldAllAsync(buyer, ev, seat);
        await visitor.NextAsync<EventAvailabilityDto>(TicketsChanged);
        await Db(db => db.SeatHolds.Where(h => h.EventId == ev.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(h => h.ExpiresAt, DateTime.UtcNow.AddMinutes(-1))));
        await Call((ISeatService s) => s.RemoveExpiredAsync());
        AssertSeats([], [], await visitor.NextAsync<EventAvailabilityDto>(TicketsChanged));

        static void AssertSeats(int[] sold, int[] held, EventAvailabilityDto? actual)
        {
            Assert.Equal(sold, actual!.Seats!.Sold);
            Assert.Equal(held, actual.Seats.Held.Select(h => h.Id));
        }
    }

    [Fact]
    public async Task Only_events_on_sale_can_be_followed()
    {
        var pending = await CreateEventAsync(status: EventStatus.Pending);
        var past = await CreateEventAsync(startsInDays: -1);
        await using var visitor = await ConnectToEventsAsync(user: null);

        foreach (var id in new[] { pending.Id, past.Id, int.MaxValue })
        {
            Assert.Null(await visitor.InvokeAsync<EventAvailabilityDto?>(nameof(EventHub.JoinEvent), id));
        }

        // Nobody was added to the group of the pending event, so the first message is the one of the other event.
        var onSale = await CreateEventAsync();
        await visitor.InvokeAsync<EventAvailabilityDto?>(nameof(EventHub.JoinEvent), onSale.Id);
        await ApproveAsync(pending.Id);
        await BuyAsync((await CreateUserAsync()).Id, onSale);
        Assert.Equal(onSale.Id, (await visitor.NextAsync<EventAvailabilityDto>(TicketsChanged)).EventId);
    }

    [Fact]
    public async Task Managers_see_the_sold_and_checked_in_tickets_of_their_own_events_only()
    {
        var manager = await CreateUserAsync(RoleNames.Manager);
        var otherManager = await CreateUserAsync(RoleNames.Manager);
        var ev = await CreateEventAsync(managerId: manager.Id);
        var otherEvent = await CreateEventAsync(managerId: otherManager.Id);
        var buyer = (await CreateUserAsync()).Id;
        await CreateCodeAsync(ev);

        await using var page = await ConnectToEventsAsync(manager);
        await using var otherPage = await ConnectToEventsAsync(otherManager);
        var current = await JoinSalesAsync(page, ev);
        Assert.Equal((0, 0, 0m), (current!.Sold, current.CheckedIn, current.Revenue));
        Assert.Null(await JoinSalesAsync(otherPage, ev));
        Assert.NotNull(await JoinSalesAsync(otherPage, otherEvent));

        var order = await BuyAsync(buyer, ev, 2, "SAVE");
        var sold = await page.NextAsync<EventSalesDto>(SalesChanged);
        Assert.Equal(0, sold.CheckedIn);
        Assert.Equal(new TicketTypeSalesDto(ev.TicketTypeId, 2, 100, 30), Assert.Single(sold.TicketTypes));

        // The second scan is refused, so it sends nothing.
        await Call((ICheckInService s) => s.CheckInAsync(manager.Id, order.TicketCodes[0]));
        await Call((ICheckInService s) => s.CheckInAsync(manager.Id, order.TicketCodes[0]));
        await Call((ICheckInService s) => s.CheckInAsync(manager.Id, order.TicketCodes[1]));
        Assert.Equal(1, (await page.NextAsync<EventSalesDto>(SalesChanged)).CheckedIn);
        Assert.Equal(2, (await page.NextAsync<EventSalesDto>(SalesChanged)).CheckedIn);

        await BuyAsync(buyer, otherEvent);
        Assert.Equal(otherEvent.Id, (await otherPage.NextAsync<EventSalesDto>(SalesChanged)).EventId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(RoleNames.User)]
    [InlineData(RoleNames.Admin)]
    public async Task Only_managers_can_follow_sales(string? role)
    {
        var ev = await CreateEventAsync();
        await using var page = await ConnectToEventsAsync(role is null ? null : await CreateUserAsync(role));

        await Assert.ThrowsAsync<HubException>(() => JoinSalesAsync(page, ev));
    }

    [Fact]
    public async Task The_notification_hub_refuses_visitors_and_users()
    {
        await AssertRefusedAsync(null, HttpStatusCode.Unauthorized);
        await AssertRefusedAsync(await CreateUserAsync(), HttpStatusCode.Forbidden);

        async Task AssertRefusedAsync(AppUser? user, HttpStatusCode expected)
        {
            var exception = await Assert.ThrowsAsync<HttpRequestException>(() => ConnectToNotificationsAsync(user));
            Assert.Equal(expected, exception.StatusCode);
        }
    }

    [Fact]
    public async Task Only_admins_can_read_the_number_of_waiting_events()
    {
        await using var admin = await ConnectToNotificationsAsync(await CreateUserAsync(RoleNames.Admin));
        await using var manager = await ConnectToNotificationsAsync(await CreateUserAsync(RoleNames.Manager));

        Assert.Equal(await PendingCountAsync(), await admin.InvokeAsync<int>(nameof(NotificationHub.GetPendingCount)));
        await Assert.ThrowsAsync<HubException>(() => manager.InvokeAsync<int>(nameof(NotificationHub.GetPendingCount)));
    }

    [Fact]
    public async Task Admins_are_told_about_new_and_changed_events_in_their_own_language()
    {
        var admin = await CreateUserAsync(RoleNames.Admin, language: Languages.Azerbaijani);
        await using var azerbaijani = await ConnectToNotificationsAsync(admin);
        await using var russian = await ConnectToNotificationsAsync(
            await CreateUserAsync(RoleNames.Admin, language: Languages.Russian));
        var ev = await CreateEventAsync();
        await using var manager = await ConnectToNotificationsAsync(await GetUserAsync(ev.ManagerId));

        // The texts of the manager, like those of all tests, are in English.
        var newId = await SubmitAsync(ev.ManagerId, ev, isNew: true);
        await AssertToastAsync(azerbaijani, "Yeni tədbir təsdiq gözləyir", "Tədbirə bax", newId);
        await AssertToastAsync(russian, "Новое мероприятие ожидает одобрения", "Посмотреть мероприятие", newId);
        Assert.Equal(await PendingCountAsync(), await russian.NextAsync<int>(PendingCountChanged));

        await SubmitAsync(ev.ManagerId, ev);
        await AssertToastAsync(azerbaijani, "Dəyişdirilmiş tədbir təsdiq gözləyir", "Tədbirə bax", ev.Id);
        await AssertToastAsync(russian, "Изменённое мероприятие ожидает одобрения", "Посмотреть мероприятие", ev.Id);
        Assert.Equal(await PendingCountAsync(), await russian.NextAsync<int>(PendingCountChanged));

        // The badge also goes down again. The manager only gets the message about the approval.
        await ApproveAsync(ev.Id);
        Assert.Equal(await PendingCountAsync(), await russian.NextAsync<int>(PendingCountChanged));
        Assert.Equal($"{ev.Title} was approved", (await manager.NextAsync<NotificationDto>(Notify)).Title);

        // Someone who is no longer an admin gets nothing, although the page is still open.
        Assert.True((await Call((IAdminUserService s) => s.ChangeRoleAsync("other", admin.Id, RoleNames.User))).Succeeded);
        Assert.DoesNotContain(await Call((IRealtimeDataService s) => s.GetAdminsAsync()), a => a.UserId == admin.Id);

        async Task AssertToastAsync(HubClient page, string title, string link, int eventId)
        {
            var toast = await page.NextAsync<NotificationDto>(Notify);
            Assert.Equal((title, $"{ev.Title} – Test User", link), (toast.Title, toast.Text, toast.LinkText));
            Assert.Equal($"/Admin/Events/Details/{eventId}", toast.Url);
        }
    }

    [Fact]
    public async Task Managers_are_told_what_admins_decide_about_their_events_in_their_own_language()
    {
        var manager = await CreateUserAsync(RoleNames.Manager, language: Languages.Russian);
        var otherManager = await CreateUserAsync(RoleNames.Manager);
        var rejected = await CreateEventAsync(status: EventStatus.Pending, managerId: manager.Id);
        var approved = await CreateEventAsync(status: EventStatus.Pending, managerId: manager.Id);
        var ownCancellation = await CreateEventAsync(managerId: manager.Id);
        var others = await CreateEventAsync(status: EventStatus.Pending, managerId: otherManager.Id);
        await using var page = await ConnectToNotificationsAsync(manager);
        await using var otherPage = await ConnectToNotificationsAsync(otherManager);

        Assert.True((await Call((IAdminEventService s) => s.RejectAsync(rejected.Id, "Bad <image>"))).Succeeded);
        await AssertToastAsync(
            $"Мероприятие отклонено: {rejected.Title}", "Причина отклонения: Bad <image>", $"/Manager/Events/Edit/{rejected.Id}");

        await ApproveAsync(approved.Id);
        await AssertToastAsync(
            $"Мероприятие одобрено: {approved.Title}", "Ваше мероприятие одобрено и опубликовано.", $"/Events/Details/{approved.Id}");

        // Managers know about their own cancellations.
        Assert.True((await Call((IEventCancellationService s) => s.CancelAsync(ownCancellation.Id, manager.Id))).Succeeded);
        Assert.True((await Call((IEventCancellationService s) => s.CancelAsync(approved.Id, managerId: null))).Succeeded);
        await AssertToastAsync(
            $"Мероприятие отменено: {approved.Title}",
            "Администратор отменил ваше мероприятие. Деньги за все оплаченные заказы возвращены.",
            $"/Manager/Events/Sales/{approved.Id}");

        await ApproveAsync(others.Id);
        Assert.Equal($"{others.Title} was approved", (await otherPage.NextAsync<NotificationDto>(Notify)).Title);

        async Task AssertToastAsync(string title, string text, string url)
        {
            var toast = await page.NextAsync<NotificationDto>(Notify);
            Assert.Equal((title, text, url), (toast.Title, toast.Text, toast.Url));
        }
    }

    [Fact]
    public async Task Pages_load_the_scripts_for_their_live_updates()
    {
        var manager = await CreateUserAsync(RoleNames.Manager);
        var ev = await CreateEventAsync(quantity: 1, managerId: manager.Id);
        var buyer = await CreateUserAsync();
        var details = $"/Events/Details/{ev.Id}";

        var client = await LoginAsync(buyer);
        var page = await client.GetStringAsync(details);
        Assert.Contains("/js/event-live", page);
        Assert.Contains("data-hub=\"/hubs/events\"", page);
        Assert.Contains("data-left=\"{0} left\"", page);
        Assert.Contains("<div id=\"purchase\">", page);
        Assert.DoesNotContain("/js/notifications", page);

        // The form is still there when the event is sold out, because a refund can make tickets available again.
        var order = await BuyAsync(buyer.Id, ev);
        page = await client.GetStringAsync(details);
        Assert.Contains("<div id=\"purchase\" hidden=\"hidden\">", page);
        Assert.Contains("id=\"buy-button\"", page);
        Assert.Contains("This event is sold out.", page);

        client = await LoginAsync(manager);
        Assert.Contains("/js/notifications", await client.GetStringAsync("/"));
        page = await client.GetStringAsync($"/Manager/Events/Sales/{ev.Id}");
        Assert.Contains($"data-live-sales=\"{ev.Id}\"", page);
        Assert.Contains($"data-live=\"sold-{ev.TicketTypeId}\">1 / 1<", page);
        Assert.Contains("data-live=\"checked-in\">0 of 1 checked in<", page);

        page = await PostAsync(client, "/Manager/CheckIn", new() { ["code"] = order.TicketCodes[0] });
        Assert.Contains("Valid ticket. Checked in.", page);
        Assert.Contains($"data-live-sales=\"{ev.Id}\"", page);
        Assert.Contains("data-live=\"checked-in\">1 of 1 checked in<", page);

        client = await LoginAsync(await CreateUserAsync(RoleNames.Admin));
        await CreateEventAsync(status: EventStatus.Pending);
        Assert.Contains(
            $"<span id=\"pending-count\" class=\"badge text-bg-danger\">{await PendingCountAsync()}</span>",
            await client.GetStringAsync("/Admin"));
    }

    private async Task<HubClient> ConnectToEventsAsync(AppUser? user) =>
        await StartAsync(new HubClient(App, EventHub.Url, await GetCookiesAsync(user))
            .Listen<EventAvailabilityDto>(TicketsChanged)
            .Listen<EventSalesDto>(SalesChanged));

    private async Task<HubClient> ConnectToNotificationsAsync(AppUser? user) =>
        await StartAsync(new HubClient(App, NotificationHub.Url, await GetCookiesAsync(user))
            .Listen<NotificationDto>(Notify)
            .Listen<int>(PendingCountChanged));

    private static async Task<HubClient> StartAsync(HubClient client)
    {
        await client.StartAsync();
        return client;
    }

    private async Task<CookieContainer> GetCookiesAsync(AppUser? user)
    {
        var cookies = new CookieContainer();
        if (user is not null)
        {
            var client = App.CreateDefaultClient(new CookieContainerHandler(cookies));
            await PostAsync(
                client, "/Account/Login", "/Account/Login",
                new() { ["Email"] = user.Email!, ["Password"] = Password }, HttpStatusCode.Redirect);
        }

        return cookies;
    }

    private static Task<EventSalesDto?> JoinSalesAsync(HubClient page, TestEvent ev) =>
        page.InvokeAsync<EventSalesDto?>(nameof(EventHub.JoinSales), ev.Id);

    private async Task ApproveAsync(int eventId) =>
        Assert.True((await Call((IAdminEventService s) => s.ApproveAsync(eventId))).Succeeded);

    /// <summary>Saves the event, or a new one with the same content, in the manager's form. Returns its id.</summary>
    private async Task<int> SubmitAsync(string managerId, TestEvent ev, bool isNew = false)
    {
        var form = new EventFormViewModel
        {
            Title = ev.Title,
            Description = "Description",
            CategoryId = ev.CategoryId,
            VenueId = ev.VenueId,
            StartDate = DateTime.UtcNow.AddDays(10),
            EndDate = DateTime.UtcNow.AddDays(11)
        };

        if (isNew)
        {
            var created = await Call((IManagerEventService s) => s.CreateAsync(managerId, form, image: null));
            Assert.True(created.Succeeded);
            return created.Value;
        }

        Assert.True((await Call((IManagerEventService s) => s.UpdateAsync(managerId, ev.Id, form, image: null))).Succeeded);
        return ev.Id;
    }

    private Task<int> PendingCountAsync() => Db(db => db.Events.CountAsync(e => e.Status == EventStatus.Pending));

    private Task<AppUser> GetUserAsync(string id) => Db(db => db.Users.AsNoTracking().SingleAsync(u => u.Id == id));
}

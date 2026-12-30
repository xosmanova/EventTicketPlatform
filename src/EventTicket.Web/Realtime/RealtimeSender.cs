using EventTicket.Application.Common;
using EventTicket.Application.Dtos;
using EventTicket.Application.Interfaces;
using EventTicket.Application.Resources;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Localization;

namespace EventTicket.Web.Realtime;

/// <summary>Creates the messages and sends them to the open pages that need them.</summary>
public class RealtimeSender(
    IRealtimeDataService data,
    IAdminEventService adminEvents,
    IHubContext<EventHub, IEventClient> eventHub,
    IHubContext<NotificationHub, INotificationClient> notificationHub,
    LinkGenerator links,
    IStringLocalizer<Texts> texts)
{
    public async Task TicketsChangedAsync(int eventId, CancellationToken token)
    {
        await AvailabilityChangedAsync(eventId, token);
        await SalesChangedAsync(eventId, token);
    }

    public async Task SalesChangedAsync(int eventId, CancellationToken token)
    {
        if (await data.GetSalesAsync(eventId, managerId: null, token) is { } sales)
        {
            await eventHub.Clients.Group(EventHub.SalesGroup(eventId)).SalesChanged(sales, token);
        }
    }

    public async Task EventSubmittedAsync(int eventId, bool isNew, CancellationToken token)
    {
        // A changed event is not public until it is approved again.
        await AvailabilityChangedAsync(eventId, token);

        var admins = await SendPendingCountAsync(token);
        if (await data.GetEventAsync(eventId, token) is not { } ev)
        {
            return;
        }

        foreach (var admin in admins)
        {
            await NotifyAsync(admin, () => new NotificationDto(
                isNew ? texts["New event waiting for approval"] : texts["Changed event waiting for approval"],
                $"{ev.Title} – {ev.ManagerName}",
                Link("Details", "Events", "Admin", eventId), texts["View the event"], "primary"), token);
        }
    }

    public async Task EventApprovedAsync(int eventId, CancellationToken token)
    {
        await AvailabilityChangedAsync(eventId, token);
        await SendPendingCountAsync(token);
        await NotifyManagerAsync(eventId, ev => new NotificationDto(
            texts["{0} was approved", ev.Title],
            texts["Your event was approved and is now public."],
            Link("Details", "Events", "", eventId), texts["View the event"], "success"), token);
    }

    public async Task EventRejectedAsync(int eventId, string reason, CancellationToken token)
    {
        await SendPendingCountAsync(token);
        await NotifyManagerAsync(eventId, ev => new NotificationDto(
            texts["{0} was rejected", ev.Title],
            $"{texts["Rejection reason:"]} {reason}",
            Link("Edit", "Events", "Manager", eventId), texts["Edit the event"], "danger"), token);
    }

    public async Task EventCancelledAsync(int eventId, bool byAdmin, CancellationToken token)
    {
        await TicketsChangedAsync(eventId, token);
        await SendPendingCountAsync(token);
        if (byAdmin)
        {
            await NotifyManagerAsync(eventId, ev => new NotificationDto(
                texts["{0} was cancelled", ev.Title],
                texts["An administrator cancelled your event. All paid orders were refunded."],
                Link("Sales", "Events", "Manager", eventId), texts["Sales"], "danger"), token);
        }
    }

    private async Task AvailabilityChangedAsync(int eventId, CancellationToken token)
    {
        if (await data.GetAvailabilityAsync(eventId, token) is { } availability)
        {
            await eventHub.Clients.Group(EventHub.TicketsGroup(eventId)).TicketsChanged(availability, token);
        }
    }

    /// <summary>
    /// Returns the admins that got it. They are read from the database every time, so someone who is no longer
    /// an admin gets nothing, even on a page that is still open.
    /// </summary>
    private async Task<IReadOnlyList<NotificationRecipient>> SendPendingCountAsync(CancellationToken token)
    {
        var admins = await data.GetAdminsAsync(token);
        var count = await adminEvents.GetPendingCountAsync(token);
        await notificationHub.Clients.Users(admins.Select(a => a.UserId).ToList()).PendingCountChanged(count, token);
        return admins;
    }

    private async Task NotifyManagerAsync(
        int eventId, Func<NotificationEvent, NotificationDto> create, CancellationToken token)
    {
        if (await data.GetEventAsync(eventId, token) is { } ev)
        {
            await NotifyAsync(ev.Manager, () => create(ev), token);
        }
    }

    private Task NotifyAsync(NotificationRecipient recipient, Func<NotificationDto> create, CancellationToken token)
    {
        using var _ = CurrentLanguage.Use(recipient.Language);
        return notificationHub.Clients.User(recipient.UserId).Notify(create(), token);
    }

    private string Link(string action, string controller, string area, int id) =>
        links.GetPathByAction(action, controller, new { area, id })
            ?? throw new InvalidOperationException($"There is no page {area}/{controller}/{action}.");
}

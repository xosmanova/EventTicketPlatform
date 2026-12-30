using EventTicket.Application.Dtos;
using EventTicket.Application.Interfaces;
using EventTicket.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace EventTicket.Web.Realtime;

public interface IEventClient
{
    Task TicketsChanged(EventAvailabilityDto availability, CancellationToken cancellationToken);

    Task SalesChanged(EventSalesDto sales, CancellationToken cancellationToken);
}

/// <summary>Live numbers of single events. Everyone can follow the tickets, only the event's manager the sales.</summary>
public class EventHub(IRealtimeDataService data) : Hub<IEventClient>
{
    public const string Url = "/hubs/events";

    public static string TicketsGroup(int eventId) => $"tickets-{eventId}";

    public static string SalesGroup(int eventId) => $"sales-{eventId}";

    /// <summary>
    /// Follows the remaining tickets of an event and returns the current ones, because they may have changed since
    /// the page was opened. Returns null, and follows nothing, when the event is not on sale.
    /// </summary>
    public async Task<EventAvailabilityDto?> JoinEvent(int eventId)
    {
        if (await data.GetAvailabilityAsync(eventId, Context.ConnectionAborted) is not { IsOnSale: true })
        {
            return null;
        }

        // Read again after joining, so no change between the two is missed.
        await Groups.AddToGroupAsync(Context.ConnectionId, TicketsGroup(eventId), Context.ConnectionAborted);
        return await data.GetAvailabilityAsync(eventId, Context.ConnectionAborted);
    }

    /// <summary>The same for the sales of one of the manager's own events. Returns null for all other events.</summary>
    [Authorize(Roles = RoleNames.Manager)]
    public async Task<EventSalesDto?> JoinSales(int eventId)
    {
        var managerId = Context.UserIdentifier!;
        if (await data.GetSalesAsync(eventId, managerId, Context.ConnectionAborted) is null)
        {
            return null;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, SalesGroup(eventId), Context.ConnectionAborted);
        return await data.GetSalesAsync(eventId, managerId, Context.ConnectionAborted);
    }
}

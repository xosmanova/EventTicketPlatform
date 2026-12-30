using EventTicket.Application.Dtos;

namespace EventTicket.Application.Interfaces;

/// <summary>Reads the current data for the messages that open pages get.</summary>
public interface IRealtimeDataService
{
    /// <summary>Also works for events that are not public any more; those are not on sale.</summary>
    Task<EventAvailabilityDto?> GetAvailabilityAsync(int eventId, CancellationToken cancellationToken = default);

    /// <param name="managerId">Limits the call to this manager's own events; null for messages of the server itself.</param>
    Task<EventSalesDto?> GetSalesAsync(int eventId, string? managerId, CancellationToken cancellationToken = default);

    Task<NotificationEvent?> GetEventAsync(int eventId, CancellationToken cancellationToken = default);

    /// <summary>All admins that are not locked at the moment.</summary>
    Task<IReadOnlyList<NotificationRecipient>> GetAdminsAsync(CancellationToken cancellationToken = default);
}

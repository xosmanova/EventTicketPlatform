using EventTicket.Application.Common;

namespace EventTicket.Application.Interfaces;

public interface IEventCancellationService
{
    /// <summary>
    /// Cancels an event and refunds all its paid orders in one transaction. Returns the number of refunded orders.
    /// </summary>
    /// <param name="managerId">Limits the call to this manager's own events; null for admins.</param>
    Task<OperationResult<int>> CancelAsync(int eventId, string? managerId);
}

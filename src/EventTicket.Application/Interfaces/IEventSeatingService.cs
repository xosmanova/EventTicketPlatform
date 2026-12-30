using EventTicket.Application.Common;
using EventTicket.Application.ViewModels;

namespace EventTicket.Application.Interfaces;

/// <summary>The rows of a manager's own events with reserved seating. All other events are treated as not found.</summary>
public interface IEventSeatingService
{
    Task<EventSeatingViewModel?> GetAsync(string managerId, int eventId);

    /// <summary>
    /// Sets the ticket type of rows; null takes a row off sale. Rows that are not in the list stay as they are.
    /// Rows with sold seats keep their type. Seats that buyers hold in a changed row are released.
    /// </summary>
    Task<OperationResult> AssignAsync(string managerId, int eventId, IReadOnlyDictionary<int, int?> ticketTypeIds);
}

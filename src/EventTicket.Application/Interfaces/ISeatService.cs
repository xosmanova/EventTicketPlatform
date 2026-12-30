using EventTicket.Application.Common;
using EventTicket.Application.ViewModels;

namespace EventTicket.Application.Interfaces;

/// <summary>The seat map of events with reserved seating, and the seats that buyers hold while they are choosing.</summary>
public interface ISeatService
{
    /// <summary>Null when the event has general admission or is not on sale.</summary>
    Task<SeatMapViewModel?> GetMapAsync(int eventId, string? userId);

    /// <summary>
    /// Holds a free seat for the user for 10 minutes and returns all seats they hold for the event. Holding a seat
    /// again does not give more time. The result is "forbidden" when the user has not confirmed their email address.
    /// </summary>
    Task<OperationResult<IReadOnlyList<SelectedSeatViewModel>>> HoldAsync(string userId, int eventId, int seatId);

    /// <summary>Gives a seat back and returns the seats that the user still holds for the event.</summary>
    Task<IReadOnlyList<SelectedSeatViewModel>> ReleaseAsync(string userId, int eventId, int seatId);

    /// <summary>Deletes the holds that have expired and returns how many. They already count for nothing before.</summary>
    Task<int> RemoveExpiredAsync(CancellationToken cancellationToken = default);
}

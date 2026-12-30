namespace EventTicket.Application.ViewModels;

/// <summary>Which ticket type the rows of an event with reserved seating have.</summary>
public class EventSeatingViewModel
{
    public int EventId { get; init; }
    public required string EventTitle { get; init; }
    public required string VenueName { get; init; }
    public bool CanEdit { get; init; }
    public required IReadOnlyList<ManagerTicketTypeViewModel> TicketTypes { get; init; }
    public required IReadOnlyList<EventSeatSectionViewModel> Sections { get; init; }
}

public record EventSeatSectionViewModel(string Name, IReadOnlyList<EventSeatRowViewModel> Rows);

/// <param name="TicketTypeId">Null when the row is not on sale.</param>
/// <param name="IsSold">Has sold seats, so its ticket type cannot be changed.</param>
public record EventSeatRowViewModel(int Id, string Name, int SeatCount, int? TicketTypeId, bool IsSold);

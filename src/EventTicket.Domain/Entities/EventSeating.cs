namespace EventTicket.Domain.Entities;

/// <summary>The ticket type of a row at an event with reserved seating. Rows without one are not on sale.</summary>
public class EventSeatRow
{
    public int EventId { get; set; }
    public Event Event { get; set; } = null!;

    public int SeatRowId { get; set; }
    public SeatRow SeatRow { get; set; } = null!;

    public int TicketTypeId { get; set; }
    public TicketType TicketType { get; set; } = null!;
}

/// <summary>
/// A seat that a buyer has selected but not bought yet. A hold that has expired counts for nothing,
/// also while it is still in the database.
/// </summary>
public class SeatHold
{
    public int EventId { get; set; }
    public Event Event { get; set; } = null!;

    public int SeatId { get; set; }
    public Seat Seat { get; set; } = null!;

    public string UserId { get; set; } = string.Empty;
    public AppUser User { get; set; } = null!;

    public DateTime ExpiresAt { get; set; }
}

/// <summary>
/// A seat that is taken by a ticket of a paid order. The key is EventId + SeatId, so the database refuses to sell
/// a seat twice for the same event. A refund deletes it, which makes the seat free again.
/// </summary>
public class SoldSeat
{
    public int EventId { get; set; }
    public Event Event { get; set; } = null!;

    public int SeatId { get; set; }
    public Seat Seat { get; set; } = null!;

    public int TicketId { get; set; }
    public Ticket Ticket { get; set; } = null!;
}

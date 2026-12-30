using EventTicket.Application.Common;

namespace EventTicket.Application.ViewModels;

public class MyTicketsViewModel
{
    /// <summary>Tickets that can be used: upcoming events first, then past ones.</summary>
    public required IReadOnlyList<MyEventTicketsViewModel> ValidTickets { get; init; }

    /// <summary>Tickets of refunded orders and cancelled events, latest event first.</summary>
    public required IReadOnlyList<MyInvalidTicketsViewModel> InvalidTickets { get; init; }
}

public class MyEventTicketsViewModel
{
    public int EventId { get; init; }
    public required string Title { get; init; }

    /// <summary>In Azerbaijan time.</summary>
    public DateTime StartDate { get; init; }

    /// <summary>In Azerbaijan time.</summary>
    public DateTime EndDate { get; init; }

    public required string VenueName { get; init; }
    public required string Address { get; init; }
    public required string City { get; init; }
    public bool IsPast { get; init; }

    /// <summary>True when the event has ended and is public. The user may already have written the review.</summary>
    public bool CanReview { get; init; }

    /// <summary>The orders the tickets were bought with. Each has its own PDF file.</summary>
    public required IReadOnlyList<int> OrderIds { get; init; }
    public required IReadOnlyList<MyTicketViewModel> Tickets { get; init; }
    public required IReadOnlyList<OrderDiscountViewModel> Discounts { get; init; }
}

public class MyTicketViewModel
{
    public required string Code { get; init; }
    public required string TicketTypeName { get; init; }

    /// <summary>Null with general admission.</summary>
    public SeatLabel? Seat { get; init; }

    public decimal UnitPrice { get; init; }
    public decimal DiscountAmount { get; init; }
    public decimal PaidPrice => UnitPrice - DiscountAmount;
    public bool IsCheckedIn { get; init; }
    public required string QrCodeDataUri { get; init; }
}

/// <summary>Tickets of one event that can no longer be used. Has no code on purpose, so none can be shown.</summary>
public class MyInvalidTicketsViewModel
{
    public required string Title { get; init; }

    /// <summary>In Azerbaijan time.</summary>
    public DateTime StartDate { get; init; }

    public required string VenueName { get; init; }
    public required string City { get; init; }
    public bool IsEventCancelled { get; init; }
    public required IReadOnlyList<InvalidTicketLine> Lines { get; init; }
    public required IReadOnlyList<OrderDiscountViewModel> Discounts { get; init; }
}

public record InvalidTicketLine(string TicketTypeName, decimal PaidPrice, int Count, bool IsRefunded);

/// <summary>An order that was bought with a discount code.</summary>
public record OrderDiscountViewModel(int OrderId, string Code, decimal Discount, decimal Paid);

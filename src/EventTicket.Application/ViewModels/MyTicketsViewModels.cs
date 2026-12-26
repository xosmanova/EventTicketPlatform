namespace EventTicket.Application.ViewModels;

public class MyEventTicketsViewModel
{
    public int EventId { get; init; }
    public required string Title { get; init; }

    /// <summary>In Azerbaijan time.</summary>
    public DateTime StartDate { get; init; }

    public required string VenueName { get; init; }
    public required string City { get; init; }
    public bool IsPast { get; init; }
    public bool IsCancelled { get; init; }
    public required IReadOnlyList<MyTicketViewModel> Tickets { get; init; }
}

public class MyTicketViewModel
{
    public required string Code { get; init; }
    public required string TicketTypeName { get; init; }
    public decimal Price { get; init; }
    public bool IsCheckedIn { get; init; }
    public required string QrCodeDataUri { get; init; }
}

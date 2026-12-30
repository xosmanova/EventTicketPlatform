using EventTicket.Application.Common;

namespace EventTicket.Application.ViewModels;

// Used for emails and the ticket PDF. All dates are in Azerbaijan time.

public class OrderSummaryViewModel
{
    public int OrderId { get; init; }
    public DateTime CreatedAt { get; init; }
    public required string CustomerName { get; init; }
    public required string CustomerEmail { get; init; }

    /// <summary>The preferred language of the customer. The email and the PDF are in this language.</summary>
    public required string Language { get; init; }

    public required string EventTitle { get; init; }
    public DateTime StartDate { get; init; }
    public DateTime EndDate { get; init; }
    public required string VenueName { get; init; }
    public required string Address { get; init; }
    public required string City { get; init; }

    /// <summary>What the buyer paid, after the discount.</summary>
    public decimal TotalPrice { get; init; }

    /// <summary>Null when the order was bought without a discount code.</summary>
    public string? DiscountCode { get; init; }

    public decimal Discount => Tickets.Sum(t => t.DiscountAmount);
    public required IReadOnlyList<OrderSummaryTicket> Tickets { get; init; }
}

/// <param name="Seat">Null with general admission.</param>
public record OrderSummaryTicket(
    string Code, string TicketTypeName, decimal UnitPrice, decimal DiscountAmount, SeatLabel? Seat = null)
{
    public decimal PaidPrice => UnitPrice - DiscountAmount;
}

public record EventSummary(
    int Id, string Title, DateTime StartDate, string VenueName, string City, string ManagerName, string ManagerEmail,
    string ManagerLanguage);

/// <summary>Someone who had paid orders for an event when it was cancelled.</summary>
public record CancelledEventBuyer(
    string Email, string Name, string Language, IReadOnlyList<int> OrderIds, decimal Refunded);

using System.ComponentModel.DataAnnotations;
using EventTicket.Application.Common;
using EventTicket.Domain.Enums;

namespace EventTicket.Application.ViewModels;

// All dates in these models are in Azerbaijan time.

public class AdminDashboardViewModel
{
    public int UserCount { get; init; }
    public int TicketsSold { get; init; }
    public decimal Revenue { get; init; }

    /// <summary>Contains every status, also those without events.</summary>
    public required IReadOnlyList<EventStatusCount> EventsByStatus { get; init; }

    /// <summary>One entry per day, oldest first, including days without sales.</summary>
    public required IReadOnlyList<DailySales> DailySales { get; init; }
}

public record EventStatusCount(EventStatus Status, int Count);

public record DailySales(DateOnly Day, decimal Revenue, int Tickets);

public class AdminEventViewModel
{
    public int Id { get; init; }
    public required string Title { get; init; }
    public required string ManagerName { get; init; }
    public DateTime StartDate { get; init; }
    public required string VenueName { get; init; }
    public required string City { get; init; }
    public EventStatus Status { get; init; }
    public int TicketsSold { get; init; }
    public int TotalTickets { get; init; }
}

public class AdminEventDetailsViewModel
{
    public int Id { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    public string? ImageUrl { get; init; }
    public required string CategoryName { get; init; }
    public required string ManagerName { get; init; }
    public string? ManagerEmail { get; init; }
    public DateTime StartDate { get; init; }
    public DateTime EndDate { get; init; }
    public DateTime CreatedAt { get; init; }
    public required string VenueName { get; init; }
    public required string City { get; init; }
    public int VenueCapacity { get; init; }
    public EventStatus Status { get; init; }
    public string? RejectionReason { get; init; }
    public bool CanCancel { get; init; }
    public required IReadOnlyList<ManagerTicketTypeViewModel> TicketTypes { get; init; }
    public int TotalTickets => TicketTypes.Sum(t => t.Quantity);
    public int TicketsSold => TicketTypes.Sum(t => t.SoldCount);
    public decimal Revenue => TicketTypes.Sum(t => t.Revenue);
}

public class AdminUserViewModel
{
    public required string Id { get; init; }
    public required string FullName { get; init; }
    public string? Email { get; init; }
    public string? Role { get; init; }
    public DateTime CreatedAt { get; init; }
    public bool IsLocked { get; init; }
}

public class CategoryViewModel
{
    public int Id { get; init; }
    public required string Name { get; init; }
    public int EventCount { get; init; }
}

public class CategoryFormViewModel
{
    [Required, StringLength(100)]
    [Display(Name = "Name")]
    public string Name { get; set; } = string.Empty;
}

public class VenueViewModel
{
    public int Id { get; init; }
    public required string Name { get; init; }
    public required string City { get; init; }
    public required string Address { get; init; }
    public int Capacity { get; init; }
    public int EventCount { get; init; }

    /// <summary>0 when the venue has no seating plan.</summary>
    public int SeatCount { get; init; }
}

public class VenueFormViewModel
{
    [Required, StringLength(200)]
    [Display(Name = "Name")]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(100)]
    [Display(Name = "City")]
    public string City { get; set; } = string.Empty;

    [Required, StringLength(300)]
    [Display(Name = "Address")]
    public string Address { get; set; } = string.Empty;

    [Required, Range(1, 1000000)]
    [Display(Name = "Capacity")]
    public int? Capacity { get; set; }

    [Range(-90.0, 90.0)]
    [Display(Name = "Latitude")]
    public decimal? Latitude { get; set; }

    [Range(-180.0, 180.0)]
    [Display(Name = "Longitude")]
    public decimal? Longitude { get; set; }
}

public class OrderFilterViewModel
{
    /// <summary>Matches the order number, customer name or email.</summary>
    public string? Search { get; set; }

    public OrderStatus? Status { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public int PageNumber { get; set; } = 1;
}

public class AdminOrderViewModel
{
    public int Id { get; init; }
    public required string CustomerName { get; init; }
    public string? CustomerEmail { get; init; }
    public string? EventTitle { get; init; }
    public int TicketCount { get; init; }
    public decimal TotalPrice { get; init; }
    public OrderStatus Status { get; init; }
    public DateTime CreatedAt { get; init; }
}

public class AdminOrderDetailsViewModel
{
    public int Id { get; init; }
    public required string CustomerName { get; init; }
    public string? CustomerEmail { get; init; }
    public decimal TotalPrice { get; init; }
    public OrderStatus Status { get; init; }
    public DateTime CreatedAt { get; init; }

    /// <summary>Null when the order was bought without a discount code.</summary>
    public string? DiscountCode { get; init; }

    public required IReadOnlyList<AdminOrderTicketViewModel> Tickets { get; init; }
    public decimal Discount => Tickets.Sum(t => t.DiscountAmount);
}

public class AdminOrderTicketViewModel
{
    public int EventId { get; init; }
    public required string EventTitle { get; init; }
    public required string TicketTypeName { get; init; }

    /// <summary>Null with general admission.</summary>
    public SeatLabel? Seat { get; init; }

    public decimal UnitPrice { get; init; }
    public decimal DiscountAmount { get; init; }
    public decimal PaidPrice => UnitPrice - DiscountAmount;
    public required string Code { get; init; }
    public DateTime? CheckedInAt { get; init; }
}

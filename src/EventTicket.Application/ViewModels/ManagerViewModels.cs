using System.ComponentModel.DataAnnotations;
using EventTicket.Application.Common;
using EventTicket.Domain.Enums;

namespace EventTicket.Application.ViewModels;

// All dates in these models are in Azerbaijan time.

public class ManagerDashboardViewModel
{
    public int EventCount { get; init; }
    public int TicketsSold { get; init; }
    public decimal Revenue { get; init; }

    /// <summary>The next events that are not rejected or cancelled.</summary>
    public required IReadOnlyList<ManagerEventViewModel> UpcomingEvents { get; init; }
}

public class ManagerEventViewModel
{
    public int Id { get; init; }
    public required string Title { get; init; }
    public DateTime StartDate { get; init; }
    public required string VenueName { get; init; }
    public required string City { get; init; }
    public EventStatus Status { get; init; }
    public string? RejectionReason { get; init; }
    public int TicketsSold { get; init; }
    public int TotalTickets { get; init; }
    public bool CanEdit { get; init; }
    public bool CanCancel { get; init; }
}

public record VenueOption(int Id, string Name, bool HasSeatingPlan);

public record EventFormOptions(IReadOnlyList<CategoryOption> Categories, IReadOnlyList<VenueOption> Venues);

public class EventFormViewModel
{
    [Required, StringLength(200)]
    [Display(Name = "Title")]
    public string Title { get; set; } = string.Empty;

    [Required, StringLength(4000)]
    [Display(Name = "Description")]
    public string Description { get; set; } = string.Empty;

    [Required(ErrorMessage = "Choose a category.")]
    [Display(Name = "Category")]
    public int? CategoryId { get; set; }

    [Required(ErrorMessage = "Choose a venue.")]
    [Display(Name = "Venue")]
    public int? VenueId { get; set; }

    /// <summary>Buyers choose their seats. Only possible at venues with a seating plan.</summary>
    [Display(Name = "Seating")]
    public bool HasReservedSeating { get; set; }

    [Required, Display(Name = "Starts")]
    public DateTime? StartDate { get; set; }

    [Required, Display(Name = "Ends")]
    public DateTime? EndDate { get; set; }
}

public class EventEditViewModel
{
    public required EventFormViewModel Form { get; set; }

    /// <summary>The choices for the form's lists. Set by the controller before showing the form.</summary>
    public EventFormOptions Options { get; set; } = new([], []);

    public string? ImageUrl { get; init; }
    public EventStatus Status { get; init; }
    public string? RejectionReason { get; init; }
    public bool CanEdit { get; init; }
}

public class TicketTypeFormViewModel
{
    [Required, StringLength(100)]
    [Display(Name = "Name")]
    public string Name { get; set; } = string.Empty;

    [Required, Range(0, 100000)]
    [Display(Name = "Price (AZN)")]
    public decimal? Price { get; set; }

    /// <summary>Required with general admission. With reserved seating, the rows decide how many tickets there are.</summary>
    [Range(1, 100000)]
    [Display(Name = "Quantity")]
    public int? Quantity { get; set; }
}

public class ManagerTicketTypeViewModel
{
    public int Id { get; init; }
    public required string Name { get; init; }
    public decimal Price { get; init; }
    public int Quantity { get; init; }
    public int SoldCount { get; init; }

    /// <summary>What buyers paid for the sold tickets, after discounts.</summary>
    public decimal Revenue { get; init; }
}

public class EventTicketTypesViewModel
{
    public int EventId { get; init; }
    public required string EventTitle { get; init; }
    public required string VenueName { get; init; }
    public int VenueCapacity { get; init; }
    public bool HasReservedSeating { get; init; }
    public bool CanEdit { get; init; }
    public required IReadOnlyList<ManagerTicketTypeViewModel> TicketTypes { get; init; }
    public TicketTypeFormViewModel NewType { get; set; } = new();
}

public class TicketTypeEditViewModel
{
    public int Id { get; init; }
    public int EventId { get; init; }
    public required string EventTitle { get; init; }
    public int SoldCount { get; init; }
    public bool HasReservedSeating { get; init; }
    public bool CanEdit { get; init; }
    public required TicketTypeFormViewModel Form { get; set; }
}

public class EventSalesViewModel
{
    public int EventId { get; init; }
    public required string EventTitle { get; init; }
    public DateTime StartDate { get; init; }
    public EventStatus Status { get; init; }
    public required IReadOnlyList<ManagerTicketTypeViewModel> TicketTypes { get; init; }
    public int TicketsSold => TicketTypes.Sum(t => t.SoldCount);
    public decimal Revenue => TicketTypes.Sum(t => t.Revenue);

    public int CheckedInCount { get; init; }
    public required IReadOnlyList<AttendeeViewModel> Attendees { get; init; }
    public int PageNumber { get; init; }
    public int TotalPages { get; init; }
}

public class AttendeeViewModel
{
    public required string FullName { get; init; }
    public string? Email { get; init; }
    public required string TicketTypeName { get; init; }

    /// <summary>Null with general admission.</summary>
    public SeatLabel? Seat { get; init; }

    public DateTime PurchasedAt { get; init; }
    public DateTime? CheckedInAt { get; init; }
}

public enum CheckInStatus
{
    CheckedIn,
    NotFound,
    OtherManagersEvent,
    EventCancelled,
    NotPaid,
    AlreadyUsed
}

public class CheckInPageViewModel
{
    /// <summary>Null until a ticket was checked.</summary>
    public CheckInResultViewModel? Result { get; init; }

    public required IReadOnlyList<CheckInEventViewModel> Events { get; init; }
}

/// <summary>Only tickets of paid orders count.</summary>
public record CheckInEventViewModel(int EventId, string Title, DateTime StartDate, int Sold, int CheckedIn);

public class CheckInResultViewModel
{
    public CheckInStatus Status { get; init; }

    // Filled in only when the ticket belongs to one of the manager's own events.
    public string? EventTitle { get; init; }
    public DateTime? EventStartDate { get; init; }
    public string? TicketTypeName { get; init; }
    public SeatLabel? Seat { get; init; }
    public string? AttendeeName { get; init; }
    public DateTime? CheckedInAt { get; init; }
}

using System.ComponentModel.DataAnnotations;
using EventTicket.Application.Common;

namespace EventTicket.Application.ViewModels;

// All dates in these models are in Azerbaijan time.

public class EventCardViewModel
{
    public int Id { get; init; }
    public required string Title { get; init; }
    public string? ImageUrl { get; init; }
    public required string CategoryName { get; init; }
    public required string VenueName { get; init; }
    public required string City { get; init; }
    public DateTime StartDate { get; init; }
    public decimal? MinPrice { get; init; }
    public bool IsSoldOut { get; init; }
    public bool IsFavorite { get; init; }

    /// <summary>Null when the event has no visible reviews, so also for every upcoming event.</summary>
    public double? AverageRating { get; init; }
}

public class EventFilterViewModel
{
    public string? Search { get; set; }
    public int? CategoryId { get; set; }
    public string? City { get; set; }

    [DataType(DataType.Date)]
    public DateOnly? Date { get; set; }

    public int PageNumber { get; set; } = 1;
}

public record CategoryOption(int Id, string Name);

public class EventListViewModel
{
    public required EventFilterViewModel Filter { get; init; }
    public required IReadOnlyList<EventCardViewModel> Events { get; init; }
    public required IReadOnlyList<CategoryOption> Categories { get; init; }
    public required IReadOnlyList<string> Cities { get; init; }
    public int TotalCount { get; init; }
    public int TotalPages { get; init; }
}

public class TicketTypeViewModel
{
    public int Id { get; init; }
    public required string Name { get; init; }
    public decimal Price { get; init; }
    public int Remaining { get; init; }
}

public class EventDetailsViewModel
{
    public int Id { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    public string? ImageUrl { get; init; }
    public required string CategoryName { get; init; }
    public DateTime StartDate { get; init; }
    public DateTime EndDate { get; init; }
    public required string VenueName { get; init; }
    public required string VenueCity { get; init; }
    public required string VenueAddress { get; init; }

    /// <summary>Null, like the longitude, when the venue has no coordinates.</summary>
    public decimal? VenueLatitude { get; init; }
    public decimal? VenueLongitude { get; init; }
    public required IReadOnlyList<TicketTypeViewModel> TicketTypes { get; init; }

    /// <summary>False once the event has started.</summary>
    public bool IsOnSale { get; init; }

    public bool HasReservedSeating { get; init; }

    /// <summary>Set by the controller of the event page when the event has reserved seating and is on sale.</summary>
    public SeatMapViewModel? SeatMap { get; set; }

    public bool IsFavorite { get; init; }

    public bool IsSoldOut => TicketTypes.All(t => t.Remaining <= 0);

    public BuyTicketsViewModel Purchase { get; set; } = new();

    /// <summary>Set by the controller of the event page. The user has to confirm their email address before buying.</summary>
    public bool MustConfirmEmail { get; set; }

    /// <summary>Set by the controller of the event page. The API has a separate address for reviews.</summary>
    public EventReviewsViewModel? Reviews { get; set; }
}

public class BuyTicketsViewModel
{
    public const int MaxTicketsPerOrder = 10;

    [Required(ErrorMessage = "Choose a ticket type.")]
    public int? TicketTypeId { get; set; }

    [Range(1, MaxTicketsPerOrder, ErrorMessage = "You can buy between {1} and {2} tickets at a time.")]
    [Display(Name = "Quantity")]
    public int Quantity { get; set; } = 1;

    [StringLength(Discounts.MaxCodeLength)]
    [Display(Name = "Discount code")]
    public string? DiscountCode { get; set; }
}

/// <param name="Subtotal">The price without the discount.</param>
/// <param name="Total">What the buyer pays. Never below 0.</param>
public record OrderPrice(decimal Subtotal, decimal Discount, decimal Total);

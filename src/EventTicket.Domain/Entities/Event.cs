using EventTicket.Domain.Enums;

namespace EventTicket.Domain.Entities;

public class Event
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public EventStatus Status { get; set; } = EventStatus.Pending;
    public string? RejectionReason { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Buyers choose seats of the venue's seating plan. Otherwise the event has general admission.
    /// </summary>
    public bool HasReservedSeating { get; set; }

    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;

    public int VenueId { get; set; }
    public Venue Venue { get; set; } = null!;

    public string ManagerId { get; set; } = string.Empty;
    public AppUser Manager { get; set; } = null!;

    public ICollection<TicketType> TicketTypes { get; set; } = new List<TicketType>();
    public ICollection<DiscountCode> DiscountCodes { get; set; } = new List<DiscountCode>();
    public ICollection<Favorite> Favorites { get; set; } = new List<Favorite>();
    public ICollection<Review> Reviews { get; set; } = new List<Review>();
}

namespace EventTicket.Domain.Entities;

/// <summary>An event that a user saved. A user can save each event once.</summary>
public class Favorite
{
    public string UserId { get; set; } = string.Empty;
    public AppUser User { get; set; } = null!;

    public int EventId { get; set; }
    public Event Event { get; set; } = null!;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

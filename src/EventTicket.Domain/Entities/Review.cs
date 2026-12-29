namespace EventTicket.Domain.Entities;

public class Review
{
    public int Id { get; set; }

    /// <summary>1 to 5 stars.</summary>
    public int Rating { get; set; }

    /// <summary>Null when the user only gave a rating.</summary>
    public string? Comment { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Set by an admin. Hidden reviews are not public and do not count in the average.</summary>
    public bool IsHidden { get; set; }

    /// <summary>The public reply of the event's manager.</summary>
    public string? ManagerReply { get; set; }
    public DateTime? RepliedAt { get; set; }

    public int EventId { get; set; }
    public Event Event { get; set; } = null!;

    public string UserId { get; set; } = string.Empty;
    public AppUser User { get; set; } = null!;
}

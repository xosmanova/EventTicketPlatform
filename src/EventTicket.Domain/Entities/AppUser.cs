using EventTicket.Domain.Constants;
using Microsoft.AspNetCore.Identity;

namespace EventTicket.Domain.Entities;

public class AppUser : IdentityUser
{
    public string FullName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>One of <see cref="Languages"/>. Emails and PDF tickets are in this language.</summary>
    public string PreferredLanguage { get; set; } = Languages.Default;

    public ICollection<Event> ManagedEvents { get; set; } = new List<Event>();
    public ICollection<Order> Orders { get; set; } = new List<Order>();
    public ICollection<Favorite> Favorites { get; set; } = new List<Favorite>();
    public ICollection<Review> Reviews { get; set; } = new List<Review>();
}

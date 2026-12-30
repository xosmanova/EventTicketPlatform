namespace EventTicket.Domain.Entities;

public class Venue
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public int Capacity { get; set; }

    /// <summary>In degrees. The latitude and longitude are either both set or both null.</summary>
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }

    /// <summary>The seating plan. Empty for venues that only have general admission.</summary>
    public ICollection<SeatSection> SeatSections { get; set; } = new List<SeatSection>();

    public ICollection<Event> Events { get; set; } = new List<Event>();
}

namespace EventTicket.Domain.Entities;

/// <summary>A part of a venue's seating plan, such as "Balcony". A venue without sections has no seating plan.</summary>
public class SeatSection
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;

    /// <summary>The order on the map.</summary>
    public int Position { get; set; }

    public int VenueId { get; set; }
    public Venue Venue { get; set; } = null!;

    public ICollection<SeatRow> Rows { get; set; } = new List<SeatRow>();
}

public class SeatRow
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;

    /// <summary>The order in the section. The first row is the nearest to the stage.</summary>
    public int Position { get; set; }

    public int SectionId { get; set; }
    public SeatSection Section { get; set; } = null!;

    public ICollection<Seat> Seats { get; set; } = new List<Seat>();
}

public class Seat
{
    public int Id { get; set; }

    /// <summary>Counts from 1 in every row.</summary>
    public int Number { get; set; }

    public int RowId { get; set; }
    public SeatRow Row { get; set; } = null!;
}

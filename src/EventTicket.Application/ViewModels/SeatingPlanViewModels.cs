using System.ComponentModel.DataAnnotations;
using EventTicket.Application.Common;

namespace EventTicket.Application.ViewModels;

/// <summary>The seating plan of a venue on the admin's page.</summary>
public class SeatingPlanViewModel
{
    public int VenueId { get; init; }
    public required string VenueName { get; init; }
    public int Capacity { get; init; }
    public required IReadOnlyList<SeatSectionViewModel> Sections { get; init; }
    public int SeatCount => Sections.Sum(s => s.SeatCount);
    public SeatSectionFormViewModel NewSection { get; init; } = new();
}

public class SeatSectionViewModel
{
    public int Id { get; init; }
    public required string Name { get; init; }
    public required IReadOnlyList<SeatRowViewModel> Rows { get; init; }
    public int SeatCount => Rows.Sum(r => r.SeatCount);
}

/// <param name="IsSold">Has a sold seat for an event that has not ended. The row can then only get longer.</param>
public record SeatRowViewModel(int Id, string Name, int SeatCount, bool IsSold);

public class SeatSectionFormViewModel
{
    [Required, StringLength(SeatRules.MaxSectionNameLength)]
    [Display(Name = "Section name")]
    public string Name { get; set; } = string.Empty;

    [Required, Range(1, SeatRules.MaxRowsPerSection)]
    [Display(Name = "Number of rows")]
    public int? RowCount { get; set; } = 10;

    [Required, Range(1, SeatRules.MaxSeatsPerRow)]
    [Display(Name = "Seats per row")]
    public int? SeatsPerRow { get; set; } = 20;
}

public class SeatSectionNameViewModel
{
    [Required, StringLength(SeatRules.MaxSectionNameLength)]
    [Display(Name = "Section name")]
    public string Name { get; set; } = string.Empty;
}

public class SeatRowFormViewModel
{
    [Required, StringLength(SeatRules.MaxRowNameLength)]
    [Display(Name = "Row")]
    public string Name { get; set; } = string.Empty;

    [Required, Range(1, SeatRules.MaxSeatsPerRow)]
    [Display(Name = "Number of seats")]
    public int? SeatCount { get; set; }
}

using EventTicket.Application.ViewModels;
using Microsoft.Extensions.Localization;

namespace EventTicket.Application.Common;

public static class SeatRules
{
    public const int MaxSectionNameLength = 50;
    public const int MaxRowNameLength = 10;
    public const int MaxRowsPerSection = 100;
    public const int MaxSeatsPerRow = 100;

    // These two keep the map and the form of the manager usable.
    public const int MaxRowsPerVenue = 500;
    public const int MaxSeatsPerVenue = 5000;

    /// <summary>How many seats one user can hold at the same time, for all events together.</summary>
    public const int MaxHeldSeats = BuyTicketsViewModel.MaxTicketsPerOrder;

    public static readonly TimeSpan HoldDuration = TimeSpan.FromMinutes(10);
}

/// <summary>Where a ticket's seat is. Null for tickets of events with general admission.</summary>
public record SeatLabel(string Section, string Row, int Number);

public static class SeatLabelExtensions
{
    public static string Seat(this IStringLocalizer texts, SeatLabel seat) =>
        texts["{0}, row {1}, seat {2}", seat.Section, seat.Row, seat.Number];
}

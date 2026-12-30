using System.ComponentModel.DataAnnotations;
using EventTicket.Application.Common;
using EventTicket.Application.Dtos;

namespace EventTicket.Application.ViewModels;

/// <summary>The seats on the page of an event with reserved seating.</summary>
public class SeatMapViewModel
{
    /// <summary>Without sections that have nothing on sale.</summary>
    public required IReadOnlyList<SeatMapSection> Sections { get; init; }

    public required EventSeatsDto State { get; init; }

    /// <summary>Empty for visitors who are not logged in.</summary>
    public required IReadOnlyList<SelectedSeatViewModel> Selected { get; init; }
}

public record SeatMapSection(string Name, IReadOnlyList<SeatMapRow> Rows);

/// <param name="TicketTypeId">Null when the row is not on sale.</param>
public record SeatMapRow(string Name, int? TicketTypeId, IReadOnlyList<SeatMapSeat> Seats);

public record SeatMapSeat(int Id, int Number);

/// <summary>A seat that is held for the current user.</summary>
/// <param name="Name">The section, row and number in the language of the user.</param>
public record SelectedSeatViewModel(int Id, string Name, string TicketTypeName, decimal Price, int SecondsLeft);

public class BuySeatsViewModel
{
    [MinLength(1, ErrorMessage = "Choose at least one seat.")]
    public List<int> SeatIds { get; set; } = [];

    [StringLength(Discounts.MaxCodeLength)]
    [Display(Name = "Discount code")]
    public string? DiscountCode { get; set; }
}

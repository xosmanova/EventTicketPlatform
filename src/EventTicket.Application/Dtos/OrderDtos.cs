using System.ComponentModel.DataAnnotations;
using EventTicket.Application.Common;
using EventTicket.Application.ViewModels;

namespace EventTicket.Application.Dtos;

public class CreateOrderDto
{
    [Range(1, int.MaxValue)]
    public int EventId { get; set; }

    [Range(1, int.MaxValue)]
    public int TicketTypeId { get; set; }

    [Range(1, BuyTicketsViewModel.MaxTicketsPerOrder)]
    public int Quantity { get; set; }

    /// <summary>Optional. Upper and lower case are the same.</summary>
    [StringLength(Discounts.MaxCodeLength)]
    public string? DiscountCode { get; set; }
}

/// <param name="TotalPrice">The amount paid, after the discount.</param>
public record OrderConfirmationDto(
    int OrderId, decimal TotalPrice, decimal DiscountAmount, IReadOnlyList<string> TicketCodes);

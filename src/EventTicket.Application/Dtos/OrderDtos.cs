using System.ComponentModel.DataAnnotations;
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
}

public record OrderConfirmationDto(int OrderId, decimal TotalPrice, IReadOnlyList<string> TicketCodes);

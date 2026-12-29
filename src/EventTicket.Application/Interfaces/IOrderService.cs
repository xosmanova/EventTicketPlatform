using EventTicket.Application.Common;
using EventTicket.Application.Dtos;
using EventTicket.Application.ViewModels;

namespace EventTicket.Application.Interfaces;

public interface IOrderService
{
    /// <summary>What an order with this discount code would cost. Reserves nothing: buying checks everything again.</summary>
    Task<OperationResult<OrderPrice>> GetPriceAsync(int eventId, int ticketTypeId, int quantity, string? discountCode);

    /// <summary>Buys tickets of one type. Never sells more than the available quantity
    /// and never uses a discount code more often than allowed. A code that cannot be used makes the purchase fail.
    /// The result is "not found" when the ticket type does not exist or is not on sale,
    /// and "forbidden" when the user has not confirmed their email address.</summary>
    Task<OperationResult<OrderConfirmationDto>> BuyTicketsAsync(
        string userId, int eventId, int ticketTypeId, int quantity, string? discountCode = null);
}

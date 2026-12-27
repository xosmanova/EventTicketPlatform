using EventTicket.Application.Common;
using EventTicket.Application.Dtos;

namespace EventTicket.Application.Interfaces;

public interface IOrderService
{
    /// <summary>Buys tickets of one type. Never sells more than the available quantity.
    /// The result is "not found" when the ticket type does not exist or is not on sale.</summary>
    Task<OperationResult<OrderConfirmationDto>> BuyTicketsAsync(string userId, int eventId, int ticketTypeId, int quantity);
}

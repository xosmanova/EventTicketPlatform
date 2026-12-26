using EventTicket.Application.Common;

namespace EventTicket.Application.Interfaces;

public interface IOrderService
{
    /// <summary>Buys tickets of one type. Never sells more than the available quantity.</summary>
    Task<OperationResult> BuyTicketsAsync(string userId, int eventId, int ticketTypeId, int quantity);
}

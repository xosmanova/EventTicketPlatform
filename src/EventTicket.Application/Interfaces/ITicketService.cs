using EventTicket.Application.ViewModels;

namespace EventTicket.Application.Interfaces;

public interface ITicketService
{
    /// <summary>Returns the user's paid and refunded tickets, grouped by event.</summary>
    Task<MyTicketsViewModel> GetMyTicketsAsync(string userId);
}

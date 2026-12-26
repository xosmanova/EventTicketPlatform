using EventTicket.Application.ViewModels;

namespace EventTicket.Application.Interfaces;

public interface ITicketService
{
    /// <summary>Returns the user's paid tickets grouped by event: upcoming events first, then past ones.</summary>
    Task<IReadOnlyList<MyEventTicketsViewModel>> GetMyTicketsAsync(string userId);
}

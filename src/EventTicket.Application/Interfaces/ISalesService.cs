using EventTicket.Application.ViewModels;

namespace EventTicket.Application.Interfaces;

public interface ISalesService
{
    /// <summary>Returns the sales of one of the manager's own events. Only paid orders count.</summary>
    Task<EventSalesViewModel?> GetEventSalesAsync(string managerId, int eventId, int pageNumber);
}

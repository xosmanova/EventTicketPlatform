using EventTicket.Application.Common;
using EventTicket.Application.ViewModels;

namespace EventTicket.Application.Interfaces;

/// <summary>Public event queries. Only approved events are ever returned.</summary>
public interface IEventService
{
    Task<IReadOnlyList<EventCardViewModel>> GetUpcomingAsync(int count);

    /// <summary>Returns one page of upcoming events, together with the choices for the filter lists.</summary>
    Task<EventListViewModel> SearchAsync(EventFilterViewModel filter);

    /// <summary>Returns one page of upcoming events only.</summary>
    Task<PagedResult<EventCardViewModel>> GetPageAsync(EventFilterViewModel filter, int pageSize);

    Task<EventDetailsViewModel?> GetDetailsAsync(int id);
}

using EventTicket.Application.Common;
using EventTicket.Application.ViewModels;

namespace EventTicket.Application.Interfaces;

/// <summary>Public event queries. Only approved events are ever returned.
/// Pass the user's id to also find out which events are their favorites.</summary>
public interface IEventService
{
    Task<IReadOnlyList<EventCardViewModel>> GetUpcomingAsync(int count, string? userId = null);

    /// <summary>Returns one page of upcoming events, together with the choices for the filter lists.</summary>
    Task<EventListViewModel> SearchAsync(EventFilterViewModel filter, string? userId = null);

    /// <summary>Returns one page of upcoming events only.</summary>
    Task<PagedResult<EventCardViewModel>> GetPageAsync(EventFilterViewModel filter, int pageSize, string? userId = null);

    Task<EventDetailsViewModel?> GetDetailsAsync(int id, string? userId = null);
}

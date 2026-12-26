using EventTicket.Application.ViewModels;

namespace EventTicket.Application.Interfaces;

/// <summary>Public event queries. Only approved events are ever returned.</summary>
public interface IEventService
{
    Task<IReadOnlyList<EventCardViewModel>> GetUpcomingAsync(int count);

    Task<EventListViewModel> SearchAsync(EventFilterViewModel filter);

    Task<EventDetailsViewModel?> GetDetailsAsync(int id);
}

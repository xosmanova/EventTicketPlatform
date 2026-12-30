using EventTicket.Application.ViewModels;

namespace EventTicket.Application.Interfaces;

public interface ICheckInService
{
    /// <summary>The next events of the manager for which people can have tickets, including running ones.</summary>
    Task<IReadOnlyList<CheckInEventViewModel>> GetEventsAsync(string managerId);

    /// <summary>Validates a ticket code and, if everything is in order, marks the ticket as used.</summary>
    Task<CheckInResultViewModel> CheckInAsync(string managerId, string code);
}

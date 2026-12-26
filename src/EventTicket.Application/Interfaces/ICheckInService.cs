using EventTicket.Application.ViewModels;

namespace EventTicket.Application.Interfaces;

public interface ICheckInService
{
    /// <summary>Validates a ticket code and, if everything is in order, marks the ticket as used.</summary>
    Task<CheckInResultViewModel> CheckInAsync(string managerId, string code);
}

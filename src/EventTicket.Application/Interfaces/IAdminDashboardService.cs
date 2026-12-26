using EventTicket.Application.ViewModels;

namespace EventTicket.Application.Interfaces;

public interface IAdminDashboardService
{
    Task<AdminDashboardViewModel> GetDashboardAsync();
}

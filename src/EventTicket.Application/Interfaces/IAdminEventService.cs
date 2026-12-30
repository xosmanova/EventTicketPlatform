using EventTicket.Application.Common;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Enums;

namespace EventTicket.Application.Interfaces;

public interface IAdminEventService
{
    /// <summary>Returns the pending events, the next one to start first.</summary>
    Task<PagedResult<AdminEventViewModel>> GetPendingAsync(int pageNumber);

    Task<int> GetPendingCountAsync(CancellationToken cancellationToken = default);

    Task<PagedResult<AdminEventViewModel>> GetEventsAsync(EventStatus? status, int pageNumber);

    Task<AdminEventDetailsViewModel?> GetDetailsAsync(int eventId);

    Task<OperationResult> ApproveAsync(int eventId);

    Task<OperationResult> RejectAsync(int eventId, string? reason);
}

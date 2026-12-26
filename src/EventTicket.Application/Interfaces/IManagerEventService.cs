using EventTicket.Application.Common;
using EventTicket.Application.ViewModels;

namespace EventTicket.Application.Interfaces;

/// <summary>A manager's own events. Events of other managers are treated as not found.</summary>
public interface IManagerEventService
{
    Task<ManagerDashboardViewModel> GetDashboardAsync(string managerId);

    Task<IReadOnlyList<ManagerEventViewModel>> GetEventsAsync(string managerId);

    Task<EventFormOptions> GetFormOptionsAsync();

    Task<EventEditViewModel?> GetForEditAsync(string managerId, int eventId);

    /// <summary>Creates a pending event and returns its id.</summary>
    Task<OperationResult<int>> CreateAsync(string managerId, EventFormViewModel form, FileUpload? image);

    /// <summary>Saves the changes and sends the event back for approval.</summary>
    Task<OperationResult> UpdateAsync(string managerId, int eventId, EventFormViewModel form, FileUpload? image);

    Task<OperationResult> CancelAsync(string managerId, int eventId);
}

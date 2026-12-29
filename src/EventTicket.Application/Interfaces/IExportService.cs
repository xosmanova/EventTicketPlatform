using EventTicket.Application.Exports;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Enums;

namespace EventTicket.Application.Interfaces;

/// <summary>Downloads of whole lists. Dates in the files are in Azerbaijan time.</summary>
public interface IExportService
{
    /// <summary>
    /// The paid tickets of one of the manager's own events. Null when the event does not exist or belongs to
    /// another manager.
    /// </summary>
    Task<ExportFile?> ExportAttendeesAsync(string managerId, int eventId, ExportFormat format);

    /// <summary>All orders that match the filter. The page number is ignored.</summary>
    Task<ExportFile> ExportOrdersAsync(OrderFilterViewModel filter, ExportFormat format);

    /// <summary>All events, or only those with the given status.</summary>
    Task<ExportFile> ExportEventsAsync(EventStatus? status, ExportFormat format);
}

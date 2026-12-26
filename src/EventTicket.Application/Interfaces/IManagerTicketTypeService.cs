using EventTicket.Application.Common;
using EventTicket.Application.ViewModels;

namespace EventTicket.Application.Interfaces;

/// <summary>Ticket types of a manager's own events. Those of other managers are treated as not found.</summary>
public interface IManagerTicketTypeService
{
    Task<EventTicketTypesViewModel?> GetForEventAsync(string managerId, int eventId);

    Task<TicketTypeEditViewModel?> GetForEditAsync(string managerId, int ticketTypeId);

    Task<OperationResult> CreateAsync(string managerId, int eventId, TicketTypeFormViewModel form);

    /// <summary>The quantity cannot go below the sold count, and the price is fixed after the first sale.</summary>
    Task<OperationResult> UpdateAsync(string managerId, int ticketTypeId, TicketTypeFormViewModel form);

    Task<OperationResult> DeleteAsync(string managerId, int ticketTypeId);
}

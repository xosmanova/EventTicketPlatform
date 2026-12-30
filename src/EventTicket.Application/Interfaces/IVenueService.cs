using EventTicket.Application.Common;
using EventTicket.Application.ViewModels;

namespace EventTicket.Application.Interfaces;

public interface IVenueService
{
    Task<IReadOnlyList<VenueViewModel>> GetAllAsync();

    Task<VenueFormViewModel?> GetForEditAsync(int id);

    Task<OperationResult> CreateAsync(VenueFormViewModel form);

    /// <summary>The capacity cannot go below the tickets offered by a current event or the seats of the seating plan.</summary>
    Task<OperationResult> UpdateAsync(int id, VenueFormViewModel form);

    /// <summary>Deletes a venue that no event uses.</summary>
    Task<OperationResult> DeleteAsync(int id);
}

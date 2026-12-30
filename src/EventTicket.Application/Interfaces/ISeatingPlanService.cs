using EventTicket.Application.Common;
using EventTicket.Application.ViewModels;

namespace EventTicket.Application.Interfaces;

/// <summary>
/// The seating plans of venues. While a seat is sold for an event that has not ended, it cannot be removed and its
/// row and section keep their names, because these are printed on the ticket. All other changes are possible;
/// the events that use the plan then offer the seats that are left.
/// </summary>
public interface ISeatingPlanService
{
    Task<SeatingPlanViewModel?> GetAsync(int venueId);

    /// <summary>Adds a section whose rows are called 1, 2, 3 and so on.</summary>
    Task<OperationResult> AddSectionAsync(int venueId, SeatSectionFormViewModel form);

    Task<OperationResult> RenameSectionAsync(int venueId, int sectionId, string name);

    Task<OperationResult> DeleteSectionAsync(int venueId, int sectionId);

    /// <summary>Adds a row at the end of the section.</summary>
    Task<OperationResult> AddRowAsync(int venueId, int sectionId, SeatRowFormViewModel form);

    /// <summary>Seats are added and removed at the end of the row.</summary>
    Task<OperationResult> UpdateRowAsync(int venueId, int rowId, SeatRowFormViewModel form);

    Task<OperationResult> DeleteRowAsync(int venueId, int rowId);
}

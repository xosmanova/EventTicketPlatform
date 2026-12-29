using EventTicket.Application.Common;
using EventTicket.Application.ViewModels;

namespace EventTicket.Application.Interfaces;

public interface IReviewService
{
    /// <summary>The visible reviews, newest first. Null when the event does not exist or is not public.</summary>
    Task<EventReviewsViewModel?> GetForEventAsync(int eventId, int pageNumber, int pageSize, string? userId = null);

    /// <summary>The user's own review, or an empty form if the user can write one.</summary>
    Task<OperationResult<ReviewEditViewModel>> GetForEditAsync(string userId, int eventId);

    /// <summary>
    /// Only users with a paid ticket can review an event, once, and only after it has ended.
    /// </summary>
    Task<OperationResult<ReviewViewModel>> CreateAsync(string userId, int eventId, ReviewFormViewModel form);

    /// <summary>Changes the user's own review. A hidden review stays hidden.</summary>
    Task<OperationResult> UpdateAsync(string userId, int eventId, ReviewFormViewModel form);

    /// <summary>Hidden reviews cannot be deleted, because the user could then post the same text again.</summary>
    Task<OperationResult> DeleteAsync(string userId, int eventId);
}

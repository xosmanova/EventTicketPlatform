using EventTicket.Application.Common;
using EventTicket.Application.ViewModels;

namespace EventTicket.Application.Interfaces;

/// <summary>Reviews of a manager's own events. Those of other managers are treated as not found.</summary>
public interface IManagerReviewService
{
    /// <summary>Newest first. Includes hidden reviews, which are marked.</summary>
    Task<ManagerReviewsViewModel> GetReviewsAsync(string managerId, int? eventId, int pageNumber);

    /// <summary>A review has one reply. Replying again replaces it.</summary>
    Task<OperationResult> ReplyAsync(string managerId, int reviewId, string? reply);
}

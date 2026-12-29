using EventTicket.Application.Common;
using EventTicket.Application.ViewModels;

namespace EventTicket.Application.Interfaces;

public interface IAdminReviewService
{
    /// <summary>Newest first. Without a filter, both visible and hidden reviews.</summary>
    Task<PagedResult<PanelReviewViewModel>> GetReviewsAsync(bool? isHidden, int pageNumber);

    Task<OperationResult> SetHiddenAsync(int reviewId, bool isHidden);
}

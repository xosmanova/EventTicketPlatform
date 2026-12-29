using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Infrastructure.Services;

public class AdminReviewService(AppDbContext db) : IAdminReviewService
{
    private const int PageSize = 20;

    public Task<PagedResult<PanelReviewViewModel>> GetReviewsAsync(bool? isHidden, int pageNumber) =>
        db.Reviews
            .Where(r => isHidden == null || r.IsHidden == isHidden)
            .OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .Select(ReviewProjections.ToPanel)
            .ToPagedResultAsync(pageNumber, PageSize);

    public async Task<OperationResult> SetHiddenAsync(int reviewId, bool isHidden) =>
        await db.Reviews
            .Where(r => r.Id == reviewId)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.IsHidden, isHidden)) > 0
            ? OperationResult.Success()
            : OperationResult.NotFound();
}

using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.Resources;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Entities;
using EventTicket.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace EventTicket.Infrastructure.Services;

public class ManagerReviewService(AppDbContext db, TimeProvider timeProvider, IStringLocalizer<Texts> texts) : IManagerReviewService
{
    private const int PageSize = 10;

    public async Task<ManagerReviewsViewModel> GetReviewsAsync(string managerId, int? eventId, int pageNumber) => new()
    {
        EventId = eventId,
        Events = await db.Events
            .Where(e => e.ManagerId == managerId && e.Reviews.Any())
            .OrderByDescending(e => e.StartDate)
            .Select(e => new EventOption(e.Id, e.Title))
            .ToListAsync(),
        Reviews = await OwnReviews(managerId)
            .Where(r => eventId == null || r.EventId == eventId)
            .OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .Select(ReviewProjections.ToPanel)
            .ToPagedResultAsync(pageNumber, PageSize)
    };

    public async Task<OperationResult> ReplyAsync(string managerId, int reviewId, string? reply)
    {
        reply = reply?.Trim();
        if (string.IsNullOrEmpty(reply) || reply.Length > ReviewRules.MaxReplyLength)
        {
            return OperationResult.Failure(texts["Enter a reply of up to {0} characters.", ReviewRules.MaxReplyLength]);
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var updated = await OwnReviews(managerId)
            .Where(r => r.Id == reviewId && !r.IsHidden)
            .ExecuteUpdateAsync(s => s
                .SetProperty(r => r.ManagerReply, reply)
                .SetProperty(r => r.RepliedAt, now));

        if (updated > 0)
        {
            return OperationResult.Success();
        }

        return await OwnReviews(managerId).AnyAsync(r => r.Id == reviewId)
            ? OperationResult.Failure(texts["An administrator has hidden this review, so it cannot get a reply."])
            : OperationResult.NotFound();
    }

    private IQueryable<Review> OwnReviews(string managerId) => db.Reviews.Where(r => r.Event.ManagerId == managerId);
}

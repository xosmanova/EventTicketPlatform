using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.Resources;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace EventTicket.Infrastructure.Services;

public class ReviewService(AppDbContext db, TimeProvider timeProvider, IStringLocalizer<Texts> texts) : IReviewService
{
    private string AlreadyReviewedMessage => texts["You have already reviewed this event."];

    private DateTime UtcNow => timeProvider.GetUtcNow().UtcDateTime;

    public async Task<EventReviewsViewModel?> GetForEventAsync(
        int eventId, int pageNumber, int pageSize, string? userId = null)
    {
        var state = await GetStateAsync(userId, eventId);
        if (state is null)
        {
            return null;
        }

        var visible = db.Reviews.Where(r => r.EventId == eventId && !r.IsHidden);
        var counts = await visible
            .GroupBy(r => r.Rating)
            .Select(g => new { Rating = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Rating, g => g.Count);
        var total = counts.Values.Sum();

        return new EventReviewsViewModel
        {
            Count = total,
            AverageRating = total == 0 ? null : counts.Sum(c => c.Key * c.Value) / (double)total,
            Breakdown = Enumerable.Range(ReviewRules.MinRating, ReviewRules.MaxRating)
                .Reverse()
                .Select(rating => new RatingCount(rating, counts.GetValueOrDefault(rating)))
                .ToList(),
            Reviews = await visible
                .OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
                .Select(ReviewProjections.ToPublic)
                .ToPagedResultAsync(pageNumber, pageSize),
            HasEnded = state.HasEnded,
            CanReview = GetError(state) is null,
            OwnReview = state.Own is { } own ? new OwnReviewViewModel(own.Rating, own.IsHidden) : null
        };
    }

    public async Task<OperationResult<ReviewEditViewModel>> GetForEditAsync(string userId, int eventId)
    {
        var state = await GetStateAsync(userId, eventId);
        if (state is null)
        {
            return OperationResult<ReviewEditViewModel>.NotFound();
        }

        // A review that exists can always be changed, also if the order was refunded later.
        if (state.Own is null && GetError(state) is { } error)
        {
            return OperationResult<ReviewEditViewModel>.Failure(error);
        }

        return OperationResult<ReviewEditViewModel>.Success(new ReviewEditViewModel
        {
            EventId = eventId,
            EventTitle = state.EventTitle,
            HasReview = state.Own is not null,
            Form = new ReviewFormViewModel { Rating = state.Own?.Rating, Comment = state.Own?.Comment }
        });
    }

    public async Task<OperationResult<ReviewViewModel>> CreateAsync(string userId, int eventId, ReviewFormViewModel form)
    {
        var state = await GetStateAsync(userId, eventId);
        if (state is null)
        {
            return OperationResult<ReviewViewModel>.NotFound();
        }

        if (GetError(state) is { } error)
        {
            return OperationResult<ReviewViewModel>.Failure(error);
        }

        var review = new Review
        {
            EventId = eventId,
            UserId = userId,
            Rating = form.Rating!.Value,
            Comment = Clean(form.Comment),
            CreatedAt = UtcNow
        };
        db.Reviews.Add(review);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            db.Entry(review).State = EntityState.Detached;

            // Another request may have saved a review after the check. The unique index refuses the second one.
            if (await OwnReview(userId, eventId).AnyAsync())
            {
                return OperationResult<ReviewViewModel>.Failure(AlreadyReviewedMessage);
            }

            throw;
        }

        return OperationResult<ReviewViewModel>.Success(
            await db.Reviews.Where(r => r.Id == review.Id).Select(ReviewProjections.ToPublic).SingleAsync());
    }

    public async Task<OperationResult> UpdateAsync(string userId, int eventId, ReviewFormViewModel form)
    {
        var rating = form.Rating!.Value;
        var comment = Clean(form.Comment);

        var updated = await OwnReview(userId, eventId)
            .Where(r => r.Event.Status == EventStatus.Approved)
            .ExecuteUpdateAsync(s => s
                .SetProperty(r => r.Rating, rating)
                .SetProperty(r => r.Comment, comment));

        return updated > 0 ? OperationResult.Success() : OperationResult.NotFound();
    }

    public async Task<OperationResult> DeleteAsync(string userId, int eventId)
    {
        if (await OwnReview(userId, eventId).Where(r => !r.IsHidden).ExecuteDeleteAsync() > 0)
        {
            return OperationResult.Success();
        }

        return await OwnReview(userId, eventId).AnyAsync()
            ? OperationResult.Failure(texts["An administrator has hidden this review, so it cannot be deleted."])
            : OperationResult.NotFound();
    }

    /// <summary>What decides whether the user can review the event. Null when the event is not public.</summary>
    private async Task<ReviewState?> GetStateAsync(string? userId, int eventId)
    {
        var now = UtcNow;

        return await db.Events
            .Where(e => e.Id == eventId && e.Status == EventStatus.Approved)
            .Select(e => new ReviewState(
                e.Title,
                e.EndDate <= now,
                e.TicketTypes.Any(t => t.Tickets.Any(k => k.Order.UserId == userId && k.Order.Status == OrderStatus.Paid)),
                e.Reviews
                    .Where(r => r.UserId == userId)
                    .OrderBy(r => r.Id)
                    .Select(r => new OwnReviewState(r.Rating, r.Comment, r.IsHidden))
                    .FirstOrDefault()))
            .SingleOrDefaultAsync();
    }

    /// <summary>Returns why the user cannot write a new review, or null if they can.</summary>
    private string? GetError(ReviewState state) => state switch
    {
        { Own: not null } => AlreadyReviewedMessage,
        { HasTicket: false } => texts["Only people who had a ticket for this event can review it."],
        { HasEnded: false } => texts["You can review this event after it has ended."],
        _ => null
    };

    private static string? Clean(string? comment) => string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();

    private IQueryable<Review> OwnReview(string userId, int eventId) =>
        db.Reviews.Where(r => r.EventId == eventId && r.UserId == userId);

    private record ReviewState(string EventTitle, bool HasEnded, bool HasTicket, OwnReviewState? Own);

    private record OwnReviewState(int Rating, string? Comment, bool IsHidden);
}

using System.Linq.Expressions;
using EventTicket.Application.Common;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Entities;

namespace EventTicket.Infrastructure.Services;

internal static class ReviewProjections
{
    public static readonly Expression<Func<Review, ReviewViewModel>> ToPublic = r => new ReviewViewModel
    {
        Id = r.Id,
        AuthorName = ReviewRules.ShortenName(r.User.FullName),
        Rating = r.Rating,
        Comment = r.Comment,
        CreatedAt = r.CreatedAt.AddHours(BakuTime.UtcOffsetHours),
        ManagerReply = r.ManagerReply,
        RepliedAt = r.RepliedAt == null ? null : r.RepliedAt.Value.AddHours(BakuTime.UtcOffsetHours)
    };

    public static readonly Expression<Func<Review, PanelReviewViewModel>> ToPanel = r => new PanelReviewViewModel
    {
        Id = r.Id,
        EventId = r.EventId,
        EventTitle = r.Event.Title,
        AuthorName = r.User.FullName,
        Rating = r.Rating,
        Comment = r.Comment,
        CreatedAt = r.CreatedAt.AddHours(BakuTime.UtcOffsetHours),
        IsHidden = r.IsHidden,
        ManagerReply = r.ManagerReply
    };
}

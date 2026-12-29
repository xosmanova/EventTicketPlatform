using System.Linq.Expressions;
using EventTicket.Application.Common;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Entities;

namespace EventTicket.Infrastructure.Services;

internal static class EventCards
{
    /// <summary>Turns events into cards. Without a user, no event is a favorite.</summary>
    public static Expression<Func<Event, EventCardViewModel>> ToCard(string? userId) => e => new EventCardViewModel
    {
        Id = e.Id,
        Title = e.Title,
        ImageUrl = e.ImageUrl,
        CategoryName = e.Category.Name,
        VenueName = e.Venue.Name,
        City = e.Venue.City,
        StartDate = e.StartDate.AddHours(BakuTime.UtcOffsetHours),
        MinPrice = e.TicketTypes.Min(t => (decimal?)t.Price),
        IsSoldOut = !e.TicketTypes.Any(t => t.SoldCount < t.Quantity),
        IsFavorite = userId != null && e.Favorites.Any(f => f.UserId == userId),
        AverageRating = e.Reviews.Where(r => !r.IsHidden).Average(r => (double?)r.Rating)
    };
}

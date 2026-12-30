using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Infrastructure.Services;

public class EventService(AppDbContext db, TimeProvider timeProvider) : IEventService
{
    private const int PageSize = 6;

    public async Task<IReadOnlyList<EventCardViewModel>> GetUpcomingAsync(int count, string? userId = null) =>
        await UpcomingApproved()
            .OrderBy(e => e.StartDate).ThenBy(e => e.Id)
            .Take(count)
            .Select(EventCards.ToCard(userId))
            .ToListAsync();

    public async Task<EventListViewModel> SearchAsync(EventFilterViewModel filter, string? userId = null)
    {
        var page = await GetPageAsync(filter, PageSize, userId);
        filter.PageNumber = page.PageNumber;

        return new EventListViewModel
        {
            Filter = filter,
            TotalCount = page.TotalCount,
            TotalPages = page.TotalPages,
            Events = page.Items,
            Categories = await db.Categories
                .OrderBy(c => c.Name)
                .Select(c => new CategoryOption(c.Id, c.Name))
                .ToListAsync(),
            Cities = await db.Venues.Select(v => v.City).Distinct().OrderBy(c => c).ToListAsync()
        };
    }

    public Task<PagedResult<EventCardViewModel>> GetPageAsync(
        EventFilterViewModel filter, int pageSize, string? userId = null)
    {
        var query = UpcomingApproved();

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var search = filter.Search.Trim();
            query = query.Where(e => e.Title.Contains(search));
        }

        if (filter.CategoryId is { } categoryId)
        {
            query = query.Where(e => e.CategoryId == categoryId);
        }

        if (!string.IsNullOrWhiteSpace(filter.City))
        {
            query = query.Where(e => e.Venue.City == filter.City);
        }

        // Skips the first and last supported dates, where the UTC conversion would overflow.
        if (filter.Date is { } date && date > DateOnly.MinValue && date < DateOnly.MaxValue)
        {
            var from = BakuTime.StartOfDayUtc(date);
            var to = from.AddDays(1);
            query = query.Where(e => e.StartDate >= from && e.StartDate < to);
        }

        return query
            .OrderBy(e => e.StartDate).ThenBy(e => e.Id)
            .Select(EventCards.ToCard(userId))
            .ToPagedResultAsync(filter.PageNumber, pageSize);
    }

    public async Task<EventDetailsViewModel?> GetDetailsAsync(int id, string? userId = null)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;

        return await db.Events
            .Where(e => e.Id == id && e.Status == EventStatus.Approved)
            .Select(e => new EventDetailsViewModel
            {
                Id = e.Id,
                Title = e.Title,
                Description = e.Description,
                ImageUrl = e.ImageUrl,
                CategoryName = e.Category.Name,
                StartDate = e.StartDate.AddHours(BakuTime.UtcOffsetHours),
                EndDate = e.EndDate.AddHours(BakuTime.UtcOffsetHours),
                VenueName = e.Venue.Name,
                VenueCity = e.Venue.City,
                VenueAddress = e.Venue.Address,
                VenueLatitude = e.Venue.Latitude,
                VenueLongitude = e.Venue.Longitude,
                IsOnSale = e.StartDate > now,
                HasReservedSeating = e.HasReservedSeating,
                IsFavorite = userId != null && e.Favorites.Any(f => f.UserId == userId),
                TicketTypes = e.TicketTypes
                    .OrderBy(t => t.Price)
                    .Select(t => new TicketTypeViewModel
                    {
                        Id = t.Id,
                        Name = t.Name,
                        Price = t.Price,
                        Remaining = t.Quantity - t.SoldCount
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync();
    }

    private IQueryable<Event> UpcomingApproved()
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        return db.Events.AsNoTracking().Where(e => e.Status == EventStatus.Approved && e.StartDate > now);
    }
}

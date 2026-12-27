using System.Linq.Expressions;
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
    private static readonly Expression<Func<Event, EventCardViewModel>> ToCard = e => new EventCardViewModel
    {
        Id = e.Id,
        Title = e.Title,
        ImageUrl = e.ImageUrl,
        CategoryName = e.Category.Name,
        VenueName = e.Venue.Name,
        City = e.Venue.City,
        StartDate = e.StartDate.AddHours(BakuTime.UtcOffsetHours),
        MinPrice = e.TicketTypes.Min(t => (decimal?)t.Price),
        IsSoldOut = !e.TicketTypes.Any(t => t.SoldCount < t.Quantity)
    };

    public async Task<IReadOnlyList<EventCardViewModel>> GetUpcomingAsync(int count) =>
        await UpcomingApproved()
            .OrderBy(e => e.StartDate).ThenBy(e => e.Id)
            .Take(count)
            .Select(ToCard)
            .ToListAsync();

    public async Task<EventListViewModel> SearchAsync(
        EventFilterViewModel filter, int pageSize = IEventService.DefaultPageSize)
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

        var totalCount = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        filter.PageNumber = Math.Clamp(filter.PageNumber, 1, totalPages);

        return new EventListViewModel
        {
            Filter = filter,
            TotalCount = totalCount,
            TotalPages = totalPages,
            Events = await query
                .OrderBy(e => e.StartDate).ThenBy(e => e.Id)
                .Skip((filter.PageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(ToCard)
                .ToListAsync(),
            Categories = await db.Categories
                .OrderBy(c => c.Name)
                .Select(c => new CategoryOption(c.Id, c.Name))
                .ToListAsync(),
            Cities = await db.Venues.Select(v => v.City).Distinct().OrderBy(c => c).ToListAsync()
        };
    }

    public async Task<EventDetailsViewModel?> GetDetailsAsync(int id)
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
                IsOnSale = e.StartDate > now,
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

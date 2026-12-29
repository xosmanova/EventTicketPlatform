using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Infrastructure.Services;

public class CalendarService(AppDbContext db, TimeProvider timeProvider) : ICalendarService
{
    public async Task<string?> GetIcsAsync(int eventId, string? userId, string eventUrl)
    {
        var ev = await db.Events
            .Where(e => e.Id == eventId
                && (e.Status == EventStatus.Approved
                    || (e.Status != EventStatus.Cancelled
                        && userId != null
                        && e.TicketTypes.Any(type => type.Tickets.Any(t =>
                            t.Order.UserId == userId && t.Order.Status == OrderStatus.Paid)))))
            .Select(e => new CalendarEventViewModel(
                e.Id,
                e.Title,
                e.StartDate.AddHours(BakuTime.UtcOffsetHours),
                e.EndDate.AddHours(BakuTime.UtcOffsetHours),
                CalendarEventViewModel.FormatLocation(e.Venue.Name, e.Venue.Address, e.Venue.City)))
            .SingleOrDefaultAsync();

        return ev is null ? null : CalendarExport.ToIcs(ev, eventUrl, timeProvider.GetUtcNow().UtcDateTime);
    }
}

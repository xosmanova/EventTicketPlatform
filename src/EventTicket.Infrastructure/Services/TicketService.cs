using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Infrastructure.Services;

public class TicketService(AppDbContext db, IQrCodeService qrCodeService, TimeProvider timeProvider) : ITicketService
{
    public async Task<IReadOnlyList<MyEventTicketsViewModel>> GetMyTicketsAsync(string userId)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;

        var tickets = await db.Tickets
            .Where(t => t.Order.UserId == userId && t.Order.Status == OrderStatus.Paid)
            .OrderBy(t => t.Id)
            .Select(t => new
            {
                t.Code,
                t.IsCheckedIn,
                TicketTypeName = t.TicketType.Name,
                t.TicketType.Price,
                t.TicketType.EventId,
                t.TicketType.Event.Title,
                t.TicketType.Event.StartDate,
                t.TicketType.Event.EndDate,
                t.TicketType.Event.Status,
                VenueName = t.TicketType.Event.Venue.Name,
                t.TicketType.Event.Venue.City
            })
            .ToListAsync();

        var events = tickets
            .GroupBy(t => t.EventId)
            .Select(group =>
            {
                var ev = group.First();
                return new MyEventTicketsViewModel
                {
                    EventId = ev.EventId,
                    Title = ev.Title,
                    StartDate = BakuTime.FromUtc(ev.StartDate),
                    VenueName = ev.VenueName,
                    City = ev.City,
                    IsPast = ev.EndDate <= now,
                    IsCancelled = ev.Status == EventStatus.Cancelled,
                    Tickets = group.Select(t => new MyTicketViewModel
                    {
                        Code = t.Code,
                        TicketTypeName = t.TicketTypeName,
                        Price = t.Price,
                        IsCheckedIn = t.IsCheckedIn,
                        QrCodeDataUri = qrCodeService.GenerateDataUri(t.Code)
                    }).ToList()
                };
            })
            .ToList();

        return
        [
            .. events.Where(e => !e.IsPast).OrderBy(e => e.StartDate),
            .. events.Where(e => e.IsPast).OrderByDescending(e => e.StartDate)
        ];
    }
}

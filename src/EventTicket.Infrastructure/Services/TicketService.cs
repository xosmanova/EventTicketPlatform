using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Infrastructure.Services;

public class TicketService(AppDbContext db, IQrCodeService qrCodeService, TimeProvider timeProvider) : ITicketService
{
    public async Task<MyTicketsViewModel> GetMyTicketsAsync(string userId)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;

        var tickets = await db.Tickets
            .Where(t => t.Order.UserId == userId
                && (t.Order.Status == OrderStatus.Paid || t.Order.Status == OrderStatus.Refunded))
            .OrderBy(t => t.Id)
            .Select(t => new
            {
                t.Code,
                t.IsCheckedIn,
                IsRefunded = t.Order.Status == OrderStatus.Refunded,
                TicketTypeName = t.TicketType.Name,
                t.TicketType.Price,
                t.TicketType.EventId,
                t.TicketType.Event.Title,
                t.TicketType.Event.StartDate,
                t.TicketType.Event.EndDate,
                IsEventCancelled = t.TicketType.Event.Status == EventStatus.Cancelled,
                VenueName = t.TicketType.Event.Venue.Name,
                t.TicketType.Event.Venue.Address,
                t.TicketType.Event.Venue.City
            })
            .ToListAsync();

        var validEvents = tickets
            .Where(t => !t.IsRefunded && !t.IsEventCancelled)
            .GroupBy(t => t.EventId)
            .Select(group =>
            {
                var ev = group.First();
                return new MyEventTicketsViewModel
                {
                    EventId = ev.EventId,
                    Title = ev.Title,
                    StartDate = BakuTime.FromUtc(ev.StartDate),
                    EndDate = BakuTime.FromUtc(ev.EndDate),
                    VenueName = ev.VenueName,
                    Address = ev.Address,
                    City = ev.City,
                    IsPast = ev.EndDate <= now,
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

        var invalidEvents = tickets
            .Where(t => t.IsRefunded || t.IsEventCancelled)
            .GroupBy(t => t.EventId)
            .Select(group =>
            {
                var ev = group.First();
                return new MyInvalidTicketsViewModel
                {
                    Title = ev.Title,
                    StartDate = BakuTime.FromUtc(ev.StartDate),
                    VenueName = ev.VenueName,
                    City = ev.City,
                    IsEventCancelled = ev.IsEventCancelled,
                    Lines = group
                        .GroupBy(t => new { t.TicketTypeName, t.Price, t.IsRefunded })
                        .Select(g => new InvalidTicketLine(g.Key.TicketTypeName, g.Key.Price, g.Count(), g.Key.IsRefunded))
                        .ToList()
                };
            });

        return new MyTicketsViewModel
        {
            ValidTickets =
            [
                .. validEvents.Where(e => !e.IsPast).OrderBy(e => e.StartDate),
                .. validEvents.Where(e => e.IsPast).OrderByDescending(e => e.StartDate)
            ],
            InvalidTickets = invalidEvents.OrderByDescending(e => e.StartDate).ToList()
        };
    }
}

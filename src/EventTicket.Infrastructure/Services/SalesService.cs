using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Infrastructure.Services;

public class SalesService(AppDbContext db) : ISalesService
{
    private const int AttendeesPerPage = 50;

    public async Task<EventSalesViewModel?> GetEventSalesAsync(string managerId, int eventId, int pageNumber)
    {
        var ev = await db.Events
            .Where(e => e.Id == eventId && e.ManagerId == managerId)
            .Select(e => new
            {
                e.Title,
                e.StartDate,
                e.Status,
                TicketTypes = e.TicketTypes
                    .OrderBy(t => t.Price)
                    .Select(t => new ManagerTicketTypeViewModel
                    {
                        Id = t.Id,
                        Name = t.Name,
                        Price = t.Price,
                        Quantity = t.Quantity,
                        SoldCount = t.SoldCount
                    })
                    .ToList()
            })
            .SingleOrDefaultAsync();

        if (ev is null)
        {
            return null;
        }

        var paidTickets = db.Tickets
            .Where(t => t.TicketType.EventId == eventId && t.Order.Status == OrderStatus.Paid);

        var totalPages = Math.Max(1, (int)Math.Ceiling(await paidTickets.CountAsync() / (double)AttendeesPerPage));
        pageNumber = Math.Clamp(pageNumber, 1, totalPages);

        return new EventSalesViewModel
        {
            EventId = eventId,
            EventTitle = ev.Title,
            StartDate = BakuTime.FromUtc(ev.StartDate),
            Status = ev.Status,
            TicketTypes = ev.TicketTypes,
            CheckedInCount = await paidTickets.CountAsync(t => t.IsCheckedIn),
            PageNumber = pageNumber,
            TotalPages = totalPages,
            Attendees = await paidTickets
                .OrderBy(t => t.Order.User.FullName).ThenBy(t => t.Id)
                .Skip((pageNumber - 1) * AttendeesPerPage)
                .Take(AttendeesPerPage)
                .Select(t => new AttendeeViewModel
                {
                    FullName = t.Order.User.FullName,
                    Email = t.Order.User.Email,
                    TicketTypeName = t.TicketType.Name,
                    PurchasedAt = t.Order.CreatedAt.AddHours(BakuTime.UtcOffsetHours),
                    CheckedInAt = t.CheckedInAt == null ? null : t.CheckedInAt.Value.AddHours(BakuTime.UtcOffsetHours)
                })
                .ToListAsync()
        };
    }
}

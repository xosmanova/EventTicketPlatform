using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Infrastructure.Services;

public class CheckInService(AppDbContext db, IRealtimeNotifier realtime, TimeProvider timeProvider) : ICheckInService
{
    private const int EventCount = 10;

    public async Task<IReadOnlyList<CheckInEventViewModel>> GetEventsAsync(string managerId)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;

        // An event that was changed after the first sale is not approved at the moment, but its tickets are valid.
        return await db.Events
            .Where(e => e.ManagerId == managerId
                && e.EndDate > now
                && (e.Status == EventStatus.Approved
                    || (e.Status != EventStatus.Cancelled && e.TicketTypes.Any(t => t.SoldCount > 0))))
            .OrderBy(e => e.StartDate).ThenBy(e => e.Id)
            .Take(EventCount)
            .Select(e => new CheckInEventViewModel(
                e.Id,
                e.Title,
                e.StartDate.AddHours(BakuTime.UtcOffsetHours),
                e.TicketTypes.Sum(t => t.SoldCount),
                db.Tickets.Count(t => t.TicketType.EventId == e.Id && t.Order.Status == OrderStatus.Paid && t.IsCheckedIn)))
            .ToListAsync();
    }

    public async Task<CheckInResultViewModel> CheckInAsync(string managerId, string code)
    {
        code = code.Trim();
        var now = timeProvider.GetUtcNow().UtcDateTime;

        // All rules are checked in a single UPDATE, so a ticket scanned at two doors at once is accepted only once.
        var checkedIn = await db.Tickets
            .Where(t => t.Code == code
                && !t.IsCheckedIn
                && t.Order.Status == OrderStatus.Paid
                && t.TicketType.Event.ManagerId == managerId
                && t.TicketType.Event.Status != EventStatus.Cancelled)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.IsCheckedIn, true)
                .SetProperty(t => t.CheckedInAt, now)) > 0;

        var ticket = await db.Tickets
            .Where(t => t.Code == code)
            .Select(t => new
            {
                t.CheckedInAt,
                t.TicketType.EventId,
                t.TicketType.Event.ManagerId,
                EventTitle = t.TicketType.Event.Title,
                EventStartDate = t.TicketType.Event.StartDate,
                EventStatus = t.TicketType.Event.Status,
                OrderStatus = t.Order.Status,
                TicketTypeName = t.TicketType.Name,
                Seat = t.SeatSection == null ? null : new SeatLabel(t.SeatSection, t.SeatRow!, t.SeatNumber!.Value),
                AttendeeName = t.Order.User.FullName
            })
            .SingleOrDefaultAsync();

        if (ticket is null)
        {
            return new CheckInResultViewModel { Status = CheckInStatus.NotFound };
        }

        if (ticket.ManagerId != managerId)
        {
            return new CheckInResultViewModel { Status = CheckInStatus.OtherManagersEvent };
        }

        if (checkedIn)
        {
            realtime.TicketCheckedIn(ticket.EventId);
        }

        return new CheckInResultViewModel
        {
            Status = checkedIn ? CheckInStatus.CheckedIn
                : ticket.EventStatus == EventStatus.Cancelled ? CheckInStatus.EventCancelled
                : ticket.OrderStatus != OrderStatus.Paid ? CheckInStatus.NotPaid
                : CheckInStatus.AlreadyUsed,
            EventTitle = ticket.EventTitle,
            EventStartDate = BakuTime.FromUtc(ticket.EventStartDate),
            TicketTypeName = ticket.TicketTypeName,
            Seat = ticket.Seat,
            AttendeeName = ticket.AttendeeName,
            CheckedInAt = ticket.CheckedInAt is { } checkedInAt ? BakuTime.FromUtc(checkedInAt) : null
        };
    }
}

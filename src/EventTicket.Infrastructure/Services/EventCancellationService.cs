using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.Resources;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Data;
using EventTicket.Infrastructure.Email;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace EventTicket.Infrastructure.Services;

public class EventCancellationService(
    AppDbContext db,
    EmailNotifications emails,
    IRealtimeNotifier realtime,
    TimeProvider timeProvider,
    IStringLocalizer<Texts> texts)
    : IEventCancellationService
{
    public async Task<OperationResult<int>> CancelAsync(int eventId, string? managerId)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var allowedEvents = db.Events.Where(e => e.Id == eventId && (managerId == null || e.ManagerId == managerId));

        if (!await allowedEvents.AnyAsync())
        {
            return OperationResult<int>.NotFound();
        }

        await using var transaction = await db.Database.BeginTransactionAsync();

        // Purchases take the same lock, so no order can slip in between the cancellation and the refunds.
        await db.LockEventAsync(eventId);

        var cancelled = await allowedEvents
            .Where(e => e.Status != EventStatus.Cancelled && e.EndDate > now)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.Status, EventStatus.Cancelled));

        if (cancelled == 0)
        {
            return OperationResult<int>.Failure(texts["This event is already cancelled or has ended."]);
        }

        var orders = db.Orders.Where(o => o.Tickets.Any(t => t.TicketType.EventId == eventId));

        // Must be read before the refund. The event lock keeps these exactly the orders that are refunded.
        var paidOrders = await orders
            .Where(o => o.Status == OrderStatus.Paid)
            .OrderBy(o => o.Id)
            .Select(o => new { o.Id, o.UserId, Email = o.User.Email!, o.User.FullName, o.User.PreferredLanguage, o.TotalPrice })
            .ToListAsync();

        var refunded = await db.RefundPaidOrdersAsync(orders);

        await transaction.CommitAsync();
        realtime.EventCancelled(eventId, byAdmin: managerId is null);
        await emails.EventCancelledAsync(eventId, paidOrders
            .GroupBy(o => o.UserId)
            .Select(g => new CancelledEventBuyer(
                g.First().Email, g.First().FullName, g.First().PreferredLanguage, g.Select(o => o.Id).ToList(),
                g.Sum(o => o.TotalPrice)))
            .ToList());
        return OperationResult<int>.Success(refunded);
    }
}

using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Infrastructure.Services;

public class EventCancellationService(AppDbContext db, TimeProvider timeProvider) : IEventCancellationService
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
            return OperationResult<int>.Failure("This event is already cancelled or has ended.");
        }

        var refunded = await db.RefundPaidOrdersAsync(
            db.Orders.Where(o => o.Tickets.Any(t => t.TicketType.EventId == eventId)));

        await transaction.CommitAsync();
        return OperationResult<int>.Success(refunded);
    }
}

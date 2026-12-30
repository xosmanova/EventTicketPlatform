using EventTicket.Application.Dtos;
using EventTicket.Application.Interfaces;
using EventTicket.Domain.Constants;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Infrastructure.Services;

public class RealtimeDataService(AppDbContext db, TimeProvider timeProvider) : IRealtimeDataService
{
    public async Task<EventAvailabilityDto?> GetAvailabilityAsync(int eventId, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;

        var ev = await db.Events
            .Where(e => e.Id == eventId)
            .Select(e => new
            {
                e.HasReservedSeating,
                IsOnSale = e.Status == EventStatus.Approved && e.StartDate > now,
                TicketTypes = e.TicketTypes.Select(t => new TicketTypeAvailabilityDto(t.Id, t.Quantity - t.SoldCount)).ToList()
            })
            .SingleOrDefaultAsync(cancellationToken);

        return ev is null
            ? null
            : new EventAvailabilityDto(
                eventId, ev.IsOnSale, ev.TicketTypes,
                ev.HasReservedSeating ? await db.GetSeatsAsync(eventId, now, cancellationToken) : null);
    }

    public Task<EventSalesDto?> GetSalesAsync(int eventId, string? managerId, CancellationToken cancellationToken) =>
        db.Events
            .Where(e => e.Id == eventId && (managerId == null || e.ManagerId == managerId))
            .Select(e => new EventSalesDto(
                e.Id,
                db.Tickets.Count(t => t.TicketType.EventId == e.Id && t.Order.Status == OrderStatus.Paid && t.IsCheckedIn),
                e.TicketTypes
                    .AsQueryable()
                    .Select(TicketTypeProjections.WithSales)
                    .Select(t => new TicketTypeSalesDto(t.Id, t.SoldCount, t.Quantity, t.Revenue))
                    .ToList()))
            .SingleOrDefaultAsync(cancellationToken);

    public Task<NotificationEvent?> GetEventAsync(int eventId, CancellationToken cancellationToken) =>
        db.Events
            .Where(e => e.Id == eventId)
            .Select(e => new NotificationEvent(
                e.Title, e.Manager.FullName, new NotificationRecipient(e.ManagerId, e.Manager.PreferredLanguage)))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<NotificationRecipient>> GetAdminsAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var adminIds =
            from userRole in db.UserRoles
            join role in db.Roles on userRole.RoleId equals role.Id
            where role.Name == RoleNames.Admin
            select userRole.UserId;

        return await db.Users
            .Where(u => adminIds.Contains(u.Id) && (u.LockoutEnd == null || u.LockoutEnd <= now))
            .Select(u => new NotificationRecipient(u.Id, u.PreferredLanguage))
            .ToListAsync(cancellationToken);
    }
}

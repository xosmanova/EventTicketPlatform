using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.Resources;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Data;
using EventTicket.Infrastructure.Email;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace EventTicket.Infrastructure.Services;

public class AdminEventService(
    AppDbContext db,
    EmailNotifications emails,
    IRealtimeNotifier realtime,
    TimeProvider timeProvider,
    IStringLocalizer<Texts> texts)
    : IAdminEventService
{
    private const int PageSize = 20;
    private const int MaxReasonLength = 1000;

    private DateTime UtcNow => timeProvider.GetUtcNow().UtcDateTime;

    public Task<PagedResult<AdminEventViewModel>> GetPendingAsync(int pageNumber) =>
        ToPageAsync(
            db.Events.Where(e => e.Status == EventStatus.Pending).OrderBy(e => e.StartDate).ThenBy(e => e.Id),
            pageNumber);

    public Task<int> GetPendingCountAsync(CancellationToken cancellationToken) =>
        db.Events.CountAsync(e => e.Status == EventStatus.Pending, cancellationToken);

    public Task<PagedResult<AdminEventViewModel>> GetEventsAsync(EventStatus? status, int pageNumber) =>
        ToPageAsync(
            db.Events.Where(e => status == null || e.Status == status)
                .OrderByDescending(e => e.StartDate).ThenBy(e => e.Id),
            pageNumber);

    public async Task<AdminEventDetailsViewModel?> GetDetailsAsync(int eventId)
    {
        var now = UtcNow;

        return await db.Events
            .Where(e => e.Id == eventId)
            .Select(e => new AdminEventDetailsViewModel
            {
                Id = e.Id,
                Title = e.Title,
                Description = e.Description,
                ImageUrl = e.ImageUrl,
                CategoryName = e.Category.Name,
                ManagerName = e.Manager.FullName,
                ManagerEmail = e.Manager.Email,
                StartDate = e.StartDate.AddHours(BakuTime.UtcOffsetHours),
                EndDate = e.EndDate.AddHours(BakuTime.UtcOffsetHours),
                CreatedAt = e.CreatedAt.AddHours(BakuTime.UtcOffsetHours),
                VenueName = e.Venue.Name,
                City = e.Venue.City,
                VenueCapacity = e.Venue.Capacity,
                Status = e.Status,
                RejectionReason = e.RejectionReason,
                CanCancel = e.Status != EventStatus.Cancelled && e.EndDate > now,
                TicketTypes = e.TicketTypes
                    .AsQueryable()
                    .OrderBy(t => t.Price)
                    .Select(TicketTypeProjections.WithSales)
                    .ToList()
            })
            .SingleOrDefaultAsync();
    }

    public async Task<OperationResult> ApproveAsync(int eventId)
    {
        var now = UtcNow;
        var updated = await db.Events
            .Where(e => e.Id == eventId && e.Status == EventStatus.Pending && e.StartDate > now)
            .ExecuteUpdateAsync(s => s
                .SetProperty(e => e.Status, EventStatus.Approved)
                .SetProperty(e => e.RejectionReason, (string?)null));

        if (updated == 0)
        {
            return await GetFailureAsync(eventId, texts["Only pending events that have not started yet can be approved."]);
        }

        realtime.EventApproved(eventId);
        await emails.EventApprovedAsync(eventId);
        return OperationResult.Success();
    }

    public async Task<OperationResult> RejectAsync(int eventId, string? reason)
    {
        reason = reason?.Trim();
        if (string.IsNullOrEmpty(reason) || reason.Length > MaxReasonLength)
        {
            return OperationResult.Failure(texts["Enter a rejection reason of up to {0} characters.", MaxReasonLength]);
        }

        var updated = await db.Events
            .Where(e => e.Id == eventId && e.Status == EventStatus.Pending)
            .ExecuteUpdateAsync(s => s
                .SetProperty(e => e.Status, EventStatus.Rejected)
                .SetProperty(e => e.RejectionReason, reason));

        if (updated == 0)
        {
            return await GetFailureAsync(eventId, texts["Only pending events can be rejected."]);
        }

        realtime.EventRejected(eventId, reason);
        await emails.EventRejectedAsync(eventId, reason);
        return OperationResult.Success();
    }

    private async Task<OperationResult> GetFailureAsync(int eventId, string message) =>
        await db.Events.AnyAsync(e => e.Id == eventId)
            ? OperationResult.Failure(message)
            : OperationResult.NotFound();

    private static Task<PagedResult<AdminEventViewModel>> ToPageAsync(IQueryable<Event> events, int pageNumber) =>
        events
            .Select(e => new AdminEventViewModel
            {
                Id = e.Id,
                Title = e.Title,
                ManagerName = e.Manager.FullName,
                StartDate = e.StartDate.AddHours(BakuTime.UtcOffsetHours),
                VenueName = e.Venue.Name,
                City = e.Venue.City,
                Status = e.Status,
                TicketsSold = e.TicketTypes.Sum(t => t.SoldCount),
                TotalTickets = e.TicketTypes.Sum(t => t.Quantity)
            })
            .ToPagedResultAsync(pageNumber, PageSize);
}

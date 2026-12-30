using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.Resources;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace EventTicket.Infrastructure.Services;

public class SeatService(
    AppDbContext db,
    IRealtimeNotifier realtime,
    TimeProvider timeProvider,
    IStringLocalizer<Texts> texts)
    : ISeatService
{
    private DateTime UtcNow => timeProvider.GetUtcNow().UtcDateTime;

    public async Task<SeatMapViewModel?> GetMapAsync(int eventId, string? userId)
    {
        var now = UtcNow;
        var sections = await db.Events
            .Where(e => e.Id == eventId && e.HasReservedSeating && e.Status == EventStatus.Approved && e.StartDate > now)
            .Select(e => e.Venue.SeatSections
                .Where(s => s.Rows.Any(r => db.EventSeatRows.Any(x => x.EventId == eventId && x.SeatRowId == r.Id)))
                .OrderBy(s => s.Position)
                .Select(s => new SeatMapSection(
                    s.Name,
                    s.Rows
                        .OrderBy(r => r.Position)
                        .Select(r => new SeatMapRow(
                            r.Name,
                            db.EventSeatRows
                                .Where(x => x.EventId == eventId && x.SeatRowId == r.Id)
                                .Select(x => (int?)x.TicketTypeId)
                                .SingleOrDefault(),
                            r.Seats.OrderBy(x => x.Number).Select(x => new SeatMapSeat(x.Id, x.Number)).ToList()))
                        .ToList()))
                .ToList())
            .SingleOrDefaultAsync();

        return sections is null
            ? null
            : new SeatMapViewModel
            {
                Sections = sections,
                State = await db.GetSeatsAsync(eventId, now),
                Selected = userId is null ? [] : await GetSelectedAsync(userId, eventId)
            };
    }

    public async Task<OperationResult<IReadOnlyList<SelectedSeatViewModel>>> HoldAsync(
        string userId, int eventId, int seatId)
    {
        if (!await db.Users.AnyAsync(u => u.Id == userId && u.EmailConfirmed))
        {
            return Failure(texts["Confirm your email address before you buy tickets."]) with { IsForbidden = true };
        }

        await using var transaction = await db.Database.BeginTransactionAsync();

        // Only one buyer at a time can take a seat of the event, and a user cannot pass the limit with two requests.
        await db.LockEventAsync(eventId);
        await db.LockUserAsync(userId);
        var now = UtcNow;

        var isOnSale = await db.EventSeatRows.AnyAsync(r => r.EventId == eventId
            && r.SeatRow.Seats.Any(s => s.Id == seatId)
            && r.Event.HasReservedSeating
            && r.Event.Status == EventStatus.Approved
            && r.Event.StartDate > now);
        if (!isOnSale)
        {
            return Failure(texts["This seat is not on sale."]) with { IsNotFound = true };
        }

        if (await db.SoldSeats.AnyAsync(s => s.EventId == eventId && s.SeatId == seatId))
        {
            return Failure(texts["This seat has just been sold. Choose another one."]);
        }

        var holderId = await db.SeatHolds
            .Where(h => h.EventId == eventId && h.SeatId == seatId && h.ExpiresAt > now)
            .Select(h => h.UserId)
            .SingleOrDefaultAsync();
        if (holderId is not null && holderId != userId)
        {
            return Failure(texts["Someone else has just selected this seat. Choose another one."]);
        }

        if (holderId is null)
        {
            if (await db.SeatHolds.CountAsync(h => h.UserId == userId && h.ExpiresAt > now) >= SeatRules.MaxHeldSeats)
            {
                return Failure(texts["You can select at most {0} seats at a time.", SeatRules.MaxHeldSeats]);
            }

            // An expired hold of somebody else can still be in the way of the key.
            await db.SeatHolds.Where(h => h.EventId == eventId && h.SeatId == seatId).ExecuteDeleteAsync();
            db.SeatHolds.Add(new SeatHold
            {
                EventId = eventId, SeatId = seatId, UserId = userId, ExpiresAt = now + SeatRules.HoldDuration
            });
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            realtime.SeatsChanged(eventId);
        }

        return OperationResult<IReadOnlyList<SelectedSeatViewModel>>.Success(await GetSelectedAsync(userId, eventId));

        static OperationResult<IReadOnlyList<SelectedSeatViewModel>> Failure(string error) =>
            OperationResult<IReadOnlyList<SelectedSeatViewModel>>.Failure(error);
    }

    public async Task<IReadOnlyList<SelectedSeatViewModel>> ReleaseAsync(string userId, int eventId, int seatId)
    {
        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            await db.LockEventAsync(eventId);
            var deleted = await db.SeatHolds
                .Where(h => h.EventId == eventId && h.SeatId == seatId && h.UserId == userId)
                .ExecuteDeleteAsync();
            await transaction.CommitAsync();

            if (deleted > 0)
            {
                realtime.SeatsChanged(eventId);
            }
        }

        return await GetSelectedAsync(userId, eventId);
    }

    public async Task<int> RemoveExpiredAsync(CancellationToken cancellationToken)
    {
        var now = UtcNow;
        var eventIds = await db.SeatHolds
            .Where(h => h.ExpiresAt <= now)
            .Select(h => h.EventId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var removed = 0;
        foreach (var eventId in eventIds)
        {
            // With the lock, this can never block a buyer in the middle of a purchase, or the other way round.
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            await db.LockEventAsync(eventId);
            removed += await db.SeatHolds
                .Where(h => h.EventId == eventId && h.ExpiresAt <= now)
                .ExecuteDeleteAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            realtime.SeatsChanged(eventId);
        }

        return removed;
    }

    private async Task<IReadOnlyList<SelectedSeatViewModel>> GetSelectedAsync(string userId, int eventId)
    {
        var now = UtcNow;
        var seats = await db.HeldSeats(userId, eventId, now).ToListAsync();

        return seats
            .Select(s => new SelectedSeatViewModel(
                s.SeatId, texts.Seat(s.Label), s.TicketTypeName, s.Price, SeatQueries.SecondsLeft(s.ExpiresAt, now)))
            .ToList();
    }
}

using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.Resources;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Entities;
using EventTicket.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace EventTicket.Infrastructure.Services;

public class EventSeatingService(
    AppDbContext db,
    IRealtimeNotifier realtime,
    TimeProvider timeProvider,
    IStringLocalizer<Texts> texts)
    : IEventSeatingService
{
    public async Task<EventSeatingViewModel?> GetAsync(string managerId, int eventId)
    {
        var editable = db.Events.Where(ManagerEventRules.IsEditable(timeProvider.GetUtcNow().UtcDateTime));

        return await OwnEvents(managerId)
            .Where(e => e.Id == eventId)
            .Select(e => new EventSeatingViewModel
            {
                EventId = e.Id,
                EventTitle = e.Title,
                VenueName = e.Venue.Name,
                CanEdit = editable.Any(x => x.Id == e.Id),
                TicketTypes = e.TicketTypes
                    .AsQueryable()
                    .OrderBy(t => t.Price)
                    .Select(TicketTypeProjections.WithSales)
                    .ToList(),
                Sections = e.Venue.SeatSections
                    .OrderBy(s => s.Position)
                    .Select(s => new EventSeatSectionViewModel(
                        s.Name,
                        s.Rows
                            .OrderBy(r => r.Position)
                            .Select(r => new EventSeatRowViewModel(
                                r.Id,
                                r.Name,
                                r.Seats.Count,
                                db.EventSeatRows
                                    .Where(x => x.EventId == e.Id && x.SeatRowId == r.Id)
                                    .Select(x => (int?)x.TicketTypeId)
                                    .SingleOrDefault(),
                                db.SoldSeats.Any(x => x.EventId == e.Id && x.Seat.RowId == r.Id)))
                            .ToList()))
                    .ToList()
            })
            .AsSplitQuery()
            .SingleOrDefaultAsync();
    }

    public async Task<OperationResult> AssignAsync(
        string managerId, int eventId, IReadOnlyDictionary<int, int?> ticketTypeIds)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.LockEventAsync(eventId);

        var venueId = await OwnEvents(managerId).Where(e => e.Id == eventId).Select(e => (int?)e.VenueId).SingleOrDefaultAsync();
        if (venueId is null)
        {
            return OperationResult.NotFound();
        }

        if (!await db.Events
            .Where(ManagerEventRules.IsEditable(timeProvider.GetUtcNow().UtcDateTime))
            .AnyAsync(e => e.Id == eventId))
        {
            return OperationResult.Failure(ManagerEventRules.NotEditableMessage(texts));
        }

        // The seating plan cannot change at the same moment.
        await db.LockVenueAsync(venueId.Value);

        var rowIds = await db.SeatRows.Where(r => r.Section.VenueId == venueId).Select(r => r.Id).ToListAsync();
        var typeIds = await db.TicketTypes.Where(t => t.EventId == eventId).Select(t => t.Id).ToListAsync();
        if (ticketTypeIds.Keys.Except(rowIds).Any() || ticketTypeIds.Values.OfType<int>().Except(typeIds).Any())
        {
            return OperationResult.Failure(texts["The seating plan or the ticket types have changed. Check the rows and save again."]);
        }

        var current = await db.EventSeatRows.Where(r => r.EventId == eventId).ToDictionaryAsync(r => r.SeatRowId);
        var changed = ticketTypeIds
            .Where(r => r.Value != current.GetValueOrDefault(r.Key)?.TicketTypeId)
            .ToDictionary();
        var changedRowIds = changed.Keys.ToList();

        if (await db.SoldSeats.AnyAsync(s => s.EventId == eventId && changedRowIds.Contains(s.Seat.RowId)))
        {
            return OperationResult.Failure(texts["The ticket type of a row with sold seats cannot be changed."]);
        }

        // The buyers would otherwise get another price than the one they saw.
        await db.SeatHolds
            .Where(h => h.EventId == eventId && changedRowIds.Contains(h.Seat.RowId))
            .ExecuteDeleteAsync();

        foreach (var (rowId, typeId) in changed)
        {
            var row = current.GetValueOrDefault(rowId);
            if (typeId is null)
            {
                db.EventSeatRows.Remove(row!);
            }
            else if (row is null)
            {
                db.EventSeatRows.Add(new EventSeatRow { EventId = eventId, SeatRowId = rowId, TicketTypeId = typeId.Value });
            }
            else
            {
                row.TicketTypeId = typeId.Value;
            }
        }

        await db.SaveChangesAsync();
        await db.UpdateSeatQuantitiesAsync(db.TicketTypes.Where(t => t.EventId == eventId));
        await transaction.CommitAsync();
        realtime.TicketsChanged(eventId);
        return OperationResult.Success();
    }

    private IQueryable<Event> OwnEvents(string managerId) =>
        db.Events.Where(e => e.ManagerId == managerId && e.HasReservedSeating);
}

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

public class SeatingPlanService(
    AppDbContext db,
    IRealtimeNotifier realtime,
    TimeProvider timeProvider,
    IStringLocalizer<Texts> texts)
    : ISeatingPlanService
{
    private string SoldMessage =>
        texts["Seats here are sold for an event that has not ended, so they cannot be renamed or removed."];

    private string DuplicateSectionMessage => texts["This venue already has a section with this name."];

    private string DuplicateRowMessage => texts["This section already has a row with this name."];

    public async Task<SeatingPlanViewModel?> GetAsync(int venueId)
    {
        var sold = SoldSeats();

        return await db.Venues
            .Where(v => v.Id == venueId)
            .Select(v => new SeatingPlanViewModel
            {
                VenueId = v.Id,
                VenueName = v.Name,
                Capacity = v.Capacity,
                Sections = v.SeatSections
                    .OrderBy(s => s.Position)
                    .Select(s => new SeatSectionViewModel
                    {
                        Id = s.Id,
                        Name = s.Name,
                        Rows = s.Rows
                            .OrderBy(r => r.Position)
                            .Select(r => new SeatRowViewModel(r.Id, r.Name, r.Seats.Count, sold.Any(x => x.Seat.RowId == r.Id)))
                            .ToList()
                    })
                    .ToList()
            })
            .AsSplitQuery()
            .SingleOrDefaultAsync();
    }

    public Task<OperationResult> AddSectionAsync(int venueId, SeatSectionFormViewModel form) =>
        ChangeAsync(venueId, async () =>
        {
            var name = form.Name.Trim();
            if (await Sections(venueId).AnyAsync(s => s.Name == name))
            {
                return OperationResult.Failure(DuplicateSectionMessage);
            }

            db.SeatSections.Add(new SeatSection
            {
                VenueId = venueId,
                Name = name,
                Position = (await Sections(venueId).MaxAsync(s => (int?)s.Position) ?? 0) + 1,
                Rows = Enumerable.Range(1, form.RowCount!.Value)
                    .Select(number => new SeatRow
                    {
                        Name = $"{number}",
                        Position = number,
                        Seats = CreateSeats(1, form.SeatsPerRow!.Value)
                    })
                    .ToList()
            });
            await db.SaveChangesAsync();
            return OperationResult.Success();
        });

    public Task<OperationResult> RenameSectionAsync(int venueId, int sectionId, string name) =>
        ChangeAsync(venueId, async () =>
        {
            name = name.Trim();
            var section = await Sections(venueId).SingleOrDefaultAsync(s => s.Id == sectionId);
            if (section is null)
            {
                return OperationResult.NotFound();
            }

            if (section.Name != name && await SoldSeats().AnyAsync(s => s.Seat.Row.SectionId == sectionId))
            {
                return OperationResult.Failure(SoldMessage);
            }

            if (await Sections(venueId).AnyAsync(s => s.Id != sectionId && s.Name == name))
            {
                return OperationResult.Failure(DuplicateSectionMessage);
            }

            section.Name = name;
            await db.SaveChangesAsync();
            return OperationResult.Success();
        });

    public Task<OperationResult> DeleteSectionAsync(int venueId, int sectionId) =>
        ChangeAsync(venueId, async () =>
        {
            if (!await Sections(venueId).AnyAsync(s => s.Id == sectionId))
            {
                return OperationResult.NotFound();
            }

            var result = await RemoveRowsAsync(db.SeatRows.Where(r => r.SectionId == sectionId));
            if (result.Succeeded)
            {
                await db.SeatSections.Where(s => s.Id == sectionId).ExecuteDeleteAsync();
            }

            return result;
        });

    public Task<OperationResult> AddRowAsync(int venueId, int sectionId, SeatRowFormViewModel form) =>
        ChangeAsync(venueId, async () =>
        {
            if (!await Sections(venueId).AnyAsync(s => s.Id == sectionId))
            {
                return OperationResult.NotFound();
            }

            var name = form.Name.Trim();
            var rows = db.SeatRows.Where(r => r.SectionId == sectionId);
            if (await rows.AnyAsync(r => r.Name == name))
            {
                return OperationResult.Failure(DuplicateRowMessage);
            }

            if (await rows.CountAsync() >= SeatRules.MaxRowsPerSection)
            {
                return OperationResult.Failure(texts["A section can have at most {0} rows.", SeatRules.MaxRowsPerSection]);
            }

            db.SeatRows.Add(new SeatRow
            {
                SectionId = sectionId,
                Name = name,
                Position = (await rows.MaxAsync(r => (int?)r.Position) ?? 0) + 1,
                Seats = CreateSeats(1, form.SeatCount!.Value)
            });
            await db.SaveChangesAsync();
            return OperationResult.Success();
        });

    public Task<OperationResult> UpdateRowAsync(int venueId, int rowId, SeatRowFormViewModel form) =>
        ChangeAsync(venueId, async () =>
        {
            var name = form.Name.Trim();
            var row = await db.SeatRows.SingleOrDefaultAsync(r => r.Id == rowId && r.Section.VenueId == venueId);
            if (row is null)
            {
                return OperationResult.NotFound();
            }

            if (row.Name != name && await SoldSeats().AnyAsync(s => s.Seat.RowId == rowId))
            {
                return OperationResult.Failure(SoldMessage);
            }

            if (await db.SeatRows.AnyAsync(r => r.Id != rowId && r.SectionId == row.SectionId && r.Name == name))
            {
                return OperationResult.Failure(DuplicateRowMessage);
            }

            var oldCount = await db.Seats.CountAsync(s => s.RowId == rowId);
            var newCount = form.SeatCount!.Value;
            if (newCount < oldCount)
            {
                var removed = await RemoveSeatsAsync(db.Seats.Where(s => s.RowId == rowId && s.Number > newCount));
                if (!removed.Succeeded)
                {
                    return removed;
                }
            }

            row.Name = name;
            foreach (var seat in CreateSeats(oldCount + 1, newCount - oldCount))
            {
                seat.RowId = rowId;
                db.Seats.Add(seat);
            }

            await db.SaveChangesAsync();
            return OperationResult.Success();
        });

    public Task<OperationResult> DeleteRowAsync(int venueId, int rowId) =>
        ChangeAsync(venueId, async () =>
            await db.SeatRows.AnyAsync(r => r.Id == rowId && r.Section.VenueId == venueId)
                ? await RemoveRowsAsync(db.SeatRows.Where(r => r.Id == rowId))
                : OperationResult.NotFound());

    /// <summary>
    /// Runs a change while no seat of the venue can be sold or held, and then updates the events that use the plan.
    /// Everything is rolled back when the change fails or the plan gets too large.
    /// </summary>
    private async Task<OperationResult> ChangeAsync(int venueId, Func<Task<OperationResult>> change)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var eventIds = await db.Events
            .Where(e => e.VenueId == venueId
                && e.HasReservedSeating
                && e.Status != EventStatus.Cancelled
                && e.EndDate > now)
            .OrderBy(e => e.Id)
            .Select(e => e.Id)
            .ToListAsync();

        await using var transaction = await db.Database.BeginTransactionAsync();
        foreach (var eventId in eventIds)
        {
            await db.LockEventAsync(eventId);
        }

        // Assigning rows to ticket types takes this lock too.
        await db.LockVenueAsync(venueId);
        var venue = await db.Venues.Where(v => v.Id == venueId).Select(v => new { v.Name, v.Capacity }).SingleOrDefaultAsync();
        if (venue is null)
        {
            return OperationResult.NotFound();
        }

        var result = await change();
        if (!result.Succeeded)
        {
            return result;
        }

        var seats = await db.Seats.CountAsync(s => s.Row.Section.VenueId == venueId);
        if (seats > venue.Capacity)
        {
            return OperationResult.Failure(
                texts["{0} holds {1} people, but the seating plan would have {2} seats.", venue.Name, venue.Capacity, seats]);
        }

        if (seats > SeatRules.MaxSeatsPerVenue)
        {
            return OperationResult.Failure(texts["A seating plan can have at most {0} seats.", SeatRules.MaxSeatsPerVenue]);
        }

        if (await db.SeatRows.CountAsync(r => r.Section.VenueId == venueId) > SeatRules.MaxRowsPerVenue)
        {
            return OperationResult.Failure(texts["A seating plan can have at most {0} rows.", SeatRules.MaxRowsPerVenue]);
        }

        await db.UpdateSeatQuantitiesAsync(db.TicketTypes.Where(t =>
            t.Event.VenueId == venueId && t.Event.HasReservedSeating && t.Event.EndDate > now));
        await transaction.CommitAsync();

        foreach (var eventId in eventIds)
        {
            realtime.TicketsChanged(eventId);
        }

        return OperationResult.Success();
    }

    private async Task<OperationResult> RemoveRowsAsync(IQueryable<SeatRow> rows)
    {
        var result = await RemoveSeatsAsync(db.Seats.Where(s => rows.Any(r => r.Id == s.RowId)));
        if (result.Succeeded)
        {
            await db.EventSeatRows.Where(e => rows.Any(r => r.Id == e.SeatRowId)).ExecuteDeleteAsync();
            await rows.ExecuteDeleteAsync();
        }

        return result;
    }

    private async Task<OperationResult> RemoveSeatsAsync(IQueryable<Seat> seats)
    {
        if (await SoldSeats().AnyAsync(sold => seats.Any(s => s.Id == sold.SeatId)))
        {
            return OperationResult.Failure(SoldMessage);
        }

        // Only those of past events are left. Their tickets keep the name of the seat.
        await db.SoldSeats.Where(sold => seats.Any(s => s.Id == sold.SeatId)).ExecuteDeleteAsync();
        await seats.ExecuteDeleteAsync();
        return OperationResult.Success();
    }

    /// <summary>The sold seats of events that have not ended.</summary>
    private IQueryable<SoldSeat> SoldSeats()
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        return db.SoldSeats.Where(s => s.Event.EndDate > now);
    }

    private IQueryable<SeatSection> Sections(int venueId) => db.SeatSections.Where(s => s.VenueId == venueId);

    private static List<Seat> CreateSeats(int firstNumber, int count) =>
        Enumerable.Range(firstNumber, Math.Max(0, count)).Select(number => new Seat { Number = number }).ToList();
}

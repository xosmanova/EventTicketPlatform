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

public class VenueService(AppDbContext db, TimeProvider timeProvider, IStringLocalizer<Texts> texts) : IVenueService
{
    private string DuplicateMessage => texts["A venue with this name already exists in this city."];

    public async Task<IReadOnlyList<VenueViewModel>> GetAllAsync() =>
        await db.Venues
            .OrderBy(v => v.City).ThenBy(v => v.Name)
            .Select(v => new VenueViewModel
            {
                Id = v.Id,
                Name = v.Name,
                City = v.City,
                Address = v.Address,
                Capacity = v.Capacity,
                EventCount = v.Events.Count,
                SeatCount = v.SeatSections.SelectMany(s => s.Rows).SelectMany(r => r.Seats).Count()
            })
            .ToListAsync();

    public async Task<VenueFormViewModel?> GetForEditAsync(int id) =>
        await db.Venues
            .Where(v => v.Id == id)
            .Select(v => new VenueFormViewModel
            {
                Name = v.Name,
                City = v.City,
                Address = v.Address,
                Capacity = v.Capacity,
                Latitude = v.Latitude,
                Longitude = v.Longitude
            })
            .SingleOrDefaultAsync();

    public async Task<OperationResult> CreateAsync(VenueFormViewModel form)
    {
        if (await IsDuplicateAsync(form, exceptId: null))
        {
            return OperationResult.Failure(DuplicateMessage);
        }

        var venue = new Venue();
        Apply(form, venue);
        db.Venues.Add(venue);
        await db.SaveChangesAsync();
        return OperationResult.Success();
    }

    public async Task<OperationResult> UpdateAsync(int id, VenueFormViewModel form)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();

        // Ticket type changes also lock the venue, so they cannot exceed the new capacity at the same moment.
        await db.LockVenueAsync(id);

        var venue = await db.Venues.FindAsync(id);
        if (venue is null)
        {
            return OperationResult.NotFound();
        }

        if (await IsDuplicateAsync(form, id))
        {
            return OperationResult.Failure(DuplicateMessage);
        }

        if (form.Capacity < venue.Capacity)
        {
            var seats = await db.Seats.CountAsync(s => s.Row.Section.VenueId == id);
            if (seats > form.Capacity)
            {
                return OperationResult.Failure(
                    texts["The capacity cannot be lower than {0}, the number of seats in the seating plan.", seats]);
            }

            var now = timeProvider.GetUtcNow().UtcDateTime;
            var largest = await db.Events
                .Where(e => e.VenueId == id && e.Status != EventStatus.Cancelled && e.EndDate > now)
                .Select(e => new { e.Title, Tickets = e.TicketTypes.Sum(t => t.Quantity) })
                .OrderByDescending(e => e.Tickets)
                .FirstOrDefaultAsync();

            if (largest?.Tickets > form.Capacity)
            {
                return OperationResult.Failure(
                    texts[
                    "The capacity cannot be lower than {0}, the number of tickets for \"{1}\".", largest.Tickets, largest.Title]);
            }
        }

        Apply(form, venue);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return OperationResult.Success();
    }

    public async Task<OperationResult> DeleteAsync(int id)
    {
        var venue = await db.Venues.FindAsync(id);
        if (venue is null)
        {
            return OperationResult.NotFound();
        }

        string inUseMessage = texts["This venue cannot be deleted because events use it."];
        if (await db.Events.AnyAsync(e => e.VenueId == id))
        {
            return OperationResult.Failure(inUseMessage);
        }

        try
        {
            db.Venues.Remove(venue);
            await db.SaveChangesAsync();
            return OperationResult.Success();
        }
        catch (DbUpdateException)
        {
            // An event started using it after the check; the foreign key blocked the delete.
            return OperationResult.Failure(inUseMessage);
        }
    }

    private Task<bool> IsDuplicateAsync(VenueFormViewModel form, int? exceptId)
    {
        var name = form.Name.Trim();
        var city = form.City.Trim();
        return db.Venues.AnyAsync(v => v.Id != exceptId && v.Name == name && v.City == city);
    }

    private static void Apply(VenueFormViewModel form, Venue venue)
    {
        venue.Name = form.Name.Trim();
        venue.City = form.City.Trim();
        venue.Address = form.Address.Trim();
        venue.Capacity = form.Capacity!.Value;
        venue.Latitude = form.Latitude;
        venue.Longitude = form.Longitude;
    }
}

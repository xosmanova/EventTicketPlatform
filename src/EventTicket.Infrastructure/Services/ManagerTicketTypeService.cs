using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.Resources;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Entities;
using EventTicket.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace EventTicket.Infrastructure.Services;

public class ManagerTicketTypeService(
    AppDbContext db,
    IRealtimeNotifier realtime,
    TimeProvider timeProvider,
    IStringLocalizer<Texts> texts)
    : IManagerTicketTypeService
{
    public async Task<EventTicketTypesViewModel?> GetForEventAsync(string managerId, int eventId)
    {
        var canEdit = await EditableEvents(managerId).AnyAsync(e => e.Id == eventId);

        return await db.Events
            .Where(e => e.Id == eventId && e.ManagerId == managerId)
            .Select(e => new EventTicketTypesViewModel
            {
                EventId = e.Id,
                EventTitle = e.Title,
                VenueName = e.Venue.Name,
                VenueCapacity = e.Venue.Capacity,
                HasReservedSeating = e.HasReservedSeating,
                CanEdit = canEdit,
                TicketTypes = e.TicketTypes
                    .AsQueryable()
                    .OrderBy(t => t.Price)
                    .Select(TicketTypeProjections.WithSales)
                    .ToList()
            })
            .SingleOrDefaultAsync();
    }

    public async Task<TicketTypeEditViewModel?> GetForEditAsync(string managerId, int ticketTypeId)
    {
        var editableEventIds = EditableEvents(managerId).Select(e => e.Id);

        return await OwnTicketTypes(managerId)
            .Where(t => t.Id == ticketTypeId)
            .Select(t => new TicketTypeEditViewModel
            {
                Id = t.Id,
                EventId = t.EventId,
                EventTitle = t.Event.Title,
                SoldCount = t.SoldCount,
                HasReservedSeating = t.Event.HasReservedSeating,
                CanEdit = editableEventIds.Contains(t.EventId),
                Form = new TicketTypeFormViewModel { Name = t.Name, Price = t.Price, Quantity = t.Quantity }
            })
            .SingleOrDefaultAsync();
    }

    public async Task<OperationResult> CreateAsync(string managerId, int eventId, TicketTypeFormViewModel form)
    {
        if (!await db.Events.AnyAsync(e => e.Id == eventId && e.ManagerId == managerId))
        {
            return OperationResult.NotFound();
        }

        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.LockEventAsync(eventId);

        // Checked after taking the lock, because the event may just have been cancelled.
        if (!await EditableEvents(managerId).AnyAsync(e => e.Id == eventId))
        {
            return OperationResult.Failure(ManagerEventRules.NotEditableMessage(texts));
        }

        // With reserved seating, the type has no tickets until it gets rows.
        var quantity = 0;
        if (!await HasReservedSeatingAsync(eventId))
        {
            if (form.Quantity is not { } entered)
            {
                return OperationResult.Failure(texts["Enter the number of tickets."]);
            }

            if (await CheckCapacityAsync(eventId, ticketTypeId: null, entered) is { } capacityError)
            {
                return OperationResult.Failure(capacityError);
            }

            quantity = entered;
        }

        db.TicketTypes.Add(new TicketType
        {
            EventId = eventId,
            Name = form.Name.Trim(),
            Price = decimal.Round(form.Price!.Value, 2),
            Quantity = quantity
        });

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        realtime.TicketsChanged(eventId);
        return OperationResult.Success();
    }

    public async Task<OperationResult> UpdateAsync(string managerId, int ticketTypeId, TicketTypeFormViewModel form)
    {
        var name = form.Name.Trim();
        var price = decimal.Round(form.Price!.Value, 2);
        var editableEventIds = EditableEvents(managerId).Select(e => e.Id);

        var eventId = await OwnTicketTypes(managerId)
            .Where(t => t.Id == ticketTypeId)
            .Select(t => (int?)t.EventId)
            .SingleOrDefaultAsync();
        if (eventId is null)
        {
            return OperationResult.NotFound();
        }

        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.LockEventAsync(eventId.Value);

        int quantity;
        if (await HasReservedSeatingAsync(eventId.Value))
        {
            // Only the rows change the number of tickets.
            quantity = await db.TicketTypes.Where(t => t.Id == ticketTypeId).Select(t => t.Quantity).SingleOrDefaultAsync();
        }
        else if (form.Quantity is { } entered)
        {
            quantity = entered;
            if (await CheckCapacityAsync(eventId.Value, ticketTypeId, quantity) is { } capacityError)
            {
                return OperationResult.Failure(capacityError);
            }
        }
        else
        {
            return OperationResult.Failure(texts["Enter the number of tickets."]);
        }

        // The price stays fixed after the first sale. Tickets store their own price, so past revenue is safe either way.
        var updated = await db.TicketTypes
            .Where(t => t.Id == ticketTypeId
                && editableEventIds.Contains(t.EventId)
                && t.SoldCount <= quantity
                && (t.SoldCount == 0 || t.Price == price))
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.Name, name)
                .SetProperty(t => t.Price, price)
                .SetProperty(t => t.Quantity, quantity));

        if (updated > 0)
        {
            await transaction.CommitAsync();
            realtime.TicketsChanged(eventId.Value);
            return OperationResult.Success();
        }

        var current = await GetForEditAsync(managerId, ticketTypeId);
        return current switch
        {
            null => OperationResult.NotFound(),
            { CanEdit: false } => OperationResult.Failure(ManagerEventRules.NotEditableMessage(texts)),
            _ when quantity < current.SoldCount => OperationResult.Failure(
                texts["The quantity cannot be lower than the {0} tickets already sold.", current.SoldCount]),
            _ => OperationResult.Failure(
                texts["The price cannot be changed after tickets have been sold. Add a new ticket type instead."])
        };
    }

    public async Task<OperationResult> DeleteAsync(string managerId, int ticketTypeId)
    {
        var editableEventIds = EditableEvents(managerId).Select(e => e.Id);
        var eventId = await OwnTicketTypes(managerId)
            .Where(t => t.Id == ticketTypeId)
            .Select(t => t.EventId)
            .SingleOrDefaultAsync();

        // Cancelled and refunded orders still have tickets, so those block deleting as well.
        var deleted = await db.TicketTypes
            .Where(t => t.Id == ticketTypeId
                && editableEventIds.Contains(t.EventId)
                && t.SoldCount == 0
                && !t.Tickets.Any()
                && !db.DiscountCodes.Any(d => d.TicketTypeId == t.Id))
            .ExecuteDeleteAsync();

        if (deleted > 0)
        {
            realtime.TicketsChanged(eventId);
            return OperationResult.Success();
        }

        var current = await GetForEditAsync(managerId, ticketTypeId);
        return current switch
        {
            null => OperationResult.NotFound(),
            { CanEdit: false } => OperationResult.Failure(ManagerEventRules.NotEditableMessage(texts)),
            _ when await db.DiscountCodes.AnyAsync(d => d.TicketTypeId == ticketTypeId) => OperationResult.Failure(
                texts["A discount code is only for this ticket type. Change that code first."]),
            _ => OperationResult.Failure(texts["A ticket type that has been ordered cannot be deleted."])
        };
    }

    /// <summary>
    /// Checks the event's total with the new quantity. Lowering a quantity is always allowed, so events
    /// that were over the limit before this rule existed can be corrected step by step.
    /// </summary>
    private async Task<string?> CheckCapacityAsync(int eventId, int? ticketTypeId, int quantity)
    {
        var ev = await db.Events
            .Where(e => e.Id == eventId)
            .Select(e => new
            {
                e.VenueId,
                OtherTickets = e.TicketTypes.Where(t => t.Id != ticketTypeId).Sum(t => t.Quantity),
                CurrentQuantity = e.TicketTypes.Where(t => t.Id == ticketTypeId).Sum(t => t.Quantity)
            })
            .SingleAsync();

        return quantity <= ev.CurrentQuantity
            ? null
            : await db.CheckVenueCapacityAsync(texts, ev.VenueId, ev.OtherTickets + quantity);
    }

    private Task<bool> HasReservedSeatingAsync(int eventId) =>
        db.Events.AnyAsync(e => e.Id == eventId && e.HasReservedSeating);

    private IQueryable<TicketType> OwnTicketTypes(string managerId) =>
        db.TicketTypes.Where(t => t.Event.ManagerId == managerId);

    private IQueryable<Event> EditableEvents(string managerId) =>
        db.Events
            .Where(e => e.ManagerId == managerId)
            .Where(ManagerEventRules.IsEditable(timeProvider.GetUtcNow().UtcDateTime));
}

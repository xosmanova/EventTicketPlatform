using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.Resources;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Localization;

namespace EventTicket.Infrastructure.Services;

public class ManagerEventService(
    AppDbContext db,
    IFileStorage fileStorage,
    IRealtimeNotifier realtime,
    TimeProvider timeProvider,
    IStringLocalizer<Texts> texts)
    : IManagerEventService
{
    private const int DashboardEventCount = 5;

    private DateTime UtcNow => timeProvider.GetUtcNow().UtcDateTime;

    public async Task<ManagerDashboardViewModel> GetDashboardAsync(string managerId)
    {
        var now = UtcNow;
        var ticketTypes = db.TicketTypes.Where(t => t.Event.ManagerId == managerId);

        return new ManagerDashboardViewModel
        {
            EventCount = await db.Events.CountAsync(e => e.ManagerId == managerId),
            // SoldCount only counts tickets of paid orders.
            TicketsSold = await ticketTypes.SumAsync(t => t.SoldCount),
            Revenue = await db.Tickets
                .Where(t => t.TicketType.Event.ManagerId == managerId && t.Order.Status == OrderStatus.Paid)
                .SumAsync(t => t.UnitPrice - t.DiscountAmount),
            UpcomingEvents = await ToViewModel(OwnEvents(managerId)
                    .Where(e => e.StartDate > now
                        && (e.Status == EventStatus.Approved || e.Status == EventStatus.Pending))
                    .OrderBy(e => e.StartDate)
                    .Take(DashboardEventCount))
                .ToListAsync()
        };
    }

    public async Task<IReadOnlyList<ManagerEventViewModel>> GetEventsAsync(string managerId) =>
        await ToViewModel(OwnEvents(managerId).OrderByDescending(e => e.StartDate)).ToListAsync();

    public async Task<EventFormOptions> GetFormOptionsAsync() => new(
        await db.Categories.OrderBy(c => c.Name).Select(c => new CategoryOption(c.Id, c.Name)).ToListAsync(),
        await db.Venues.OrderBy(v => v.City).ThenBy(v => v.Name)
            .Select(v => new VenueOption(v.Id, v.City + " – " + v.Name, v.SeatSections.Any())).ToListAsync());

    public async Task<EventEditViewModel?> GetForEditAsync(string managerId, int eventId)
    {
        var ev = await OwnEvents(managerId).AsNoTracking().SingleOrDefaultAsync(e => e.Id == eventId);
        if (ev is null)
        {
            return null;
        }

        return new EventEditViewModel
        {
            ImageUrl = ev.ImageUrl,
            Status = ev.Status,
            RejectionReason = ev.RejectionReason,
            CanEdit = IsEditable(ev),
            Form = new EventFormViewModel
            {
                Title = ev.Title,
                Description = ev.Description,
                CategoryId = ev.CategoryId,
                VenueId = ev.VenueId,
                HasReservedSeating = ev.HasReservedSeating,
                StartDate = BakuTime.FromUtc(ev.StartDate),
                EndDate = BakuTime.FromUtc(ev.EndDate)
            }
        };
    }

    public async Task<OperationResult<int>> CreateAsync(string managerId, EventFormViewModel form, FileUpload? image)
    {
        var ev = new Event { ManagerId = managerId, CreatedAt = UtcNow };
        var result = await SaveAsync(ev, form, image);

        if (!result.Succeeded)
        {
            return OperationResult<int>.Failure([.. result.Errors]);
        }

        realtime.EventSubmitted(ev.Id, isNew: true);
        return OperationResult<int>.Success(ev.Id);
    }

    public async Task<OperationResult> UpdateAsync(string managerId, int eventId, EventFormViewModel form, FileUpload? image)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.LockEventAsync(eventId);

        var ev = await OwnEvents(managerId).SingleOrDefaultAsync(e => e.Id == eventId);
        if (ev is null)
        {
            return OperationResult.NotFound();
        }

        if (!IsEditable(ev))
        {
            return OperationResult.Failure(ManagerEventRules.NotEditableMessage(texts));
        }

        var result = await SaveAsync(ev, form, image, transaction);
        if (result.Succeeded)
        {
            realtime.EventSubmitted(eventId, isNew: false);
        }

        return result;
    }

    private async Task<OperationResult> SaveAsync(
        Event ev, EventFormViewModel form, FileUpload? image, IDbContextTransaction? transaction = null)
    {
        var errors = await ValidateAsync(form);

        // The rows of an event belong to its venue, so they are chosen again after such a change.
        var changesSeating = ev.HasReservedSeating != form.HasReservedSeating
            || (ev.HasReservedSeating && ev.VenueId != form.VenueId);
        if (ev.Id != 0 && changesSeating && await db.TicketTypes.AnyAsync(t => t.EventId == ev.Id && t.SoldCount > 0))
        {
            errors.Add(texts["The seating cannot be changed after tickets have been sold, and an event with reserved seating cannot move to another venue."]);
        }

        // A new event has no tickets yet, so the capacity only matters when an existing event moves.
        // With reserved seating, the event has no tickets until its rows are chosen.
        if (errors.Count == 0 && ev.Id != 0 && ev.VenueId != form.VenueId && !form.HasReservedSeating)
        {
            var totalTickets = await db.TicketTypes.Where(t => t.EventId == ev.Id).SumAsync(t => t.Quantity);
            if (await db.CheckVenueCapacityAsync(texts, form.VenueId!.Value, totalTickets) is { } capacityError)
            {
                errors.Add(capacityError);
            }
        }

        string? extension = null;
        if (image is not null)
        {
            if (image.Length > ImageFile.MaxBytes)
            {
                errors.Add(texts["The image cannot be larger than {0} MB.", ImageFile.MaxMegabytes]);
            }
            else if ((extension = await ImageFile.DetectExtensionAsync(image.Content)) is null)
            {
                errors.Add(texts["The image must be a JPEG, PNG or WebP file."]);
            }
        }

        if (errors.Count > 0)
        {
            return OperationResult.Failure([.. errors]);
        }

        ev.Title = form.Title.Trim();
        ev.Description = form.Description.Trim();
        ev.CategoryId = form.CategoryId!.Value;
        ev.VenueId = form.VenueId!.Value;
        ev.HasReservedSeating = form.HasReservedSeating;
        ev.StartDate = BakuTime.ToUtc(form.StartDate!.Value);
        ev.EndDate = BakuTime.ToUtc(form.EndDate!.Value);

        // Every new or changed event has to be approved by an admin.
        ev.Status = EventStatus.Pending;
        ev.RejectionReason = null;

        var oldImageUrl = ev.ImageUrl;
        if (extension is not null)
        {
            ev.ImageUrl = await fileStorage.SaveAsync(image!.Content, extension);
        }

        if (ev.Id == 0)
        {
            db.Events.Add(ev);
        }

        try
        {
            await db.SaveChangesAsync();
            if (transaction is not null)
            {
                if (changesSeating)
                {
                    await ResetSeatsAsync(ev);
                }

                await transaction.CommitAsync();
            }
        }
        catch when (extension is not null)
        {
            fileStorage.Delete(ev.ImageUrl);
            throw;
        }

        if (extension is not null)
        {
            fileStorage.Delete(oldImageUrl);
        }

        return OperationResult.Success();
    }

    /// <summary>
    /// Forgets the rows and the held seats. The ticket types get new rows later, or keep their quantity when the
    /// event now has general admission.
    /// </summary>
    private async Task ResetSeatsAsync(Event ev)
    {
        await db.EventSeatRows.Where(r => r.EventId == ev.Id).ExecuteDeleteAsync();
        await db.SeatHolds.Where(h => h.EventId == ev.Id).ExecuteDeleteAsync();
        if (ev.HasReservedSeating)
        {
            await db.UpdateSeatQuantitiesAsync(db.TicketTypes.Where(t => t.EventId == ev.Id));
        }
    }

    private async Task<List<string>> ValidateAsync(EventFormViewModel form)
    {
        var errors = new List<string>();

        if (form.StartDate <= BakuTime.FromUtc(UtcNow))
        {
            errors.Add(texts["The event must start in the future."]);
        }

        if (form.EndDate <= form.StartDate)
        {
            errors.Add(texts["The event must end after it starts."]);
        }

        if (!await db.Categories.AnyAsync(c => c.Id == form.CategoryId))
        {
            errors.Add(texts["The selected category does not exist."]);
        }

        if (!await db.Venues.AnyAsync(v => v.Id == form.VenueId))
        {
            errors.Add(texts["The selected venue does not exist."]);
        }

        if (form.HasReservedSeating && !await db.SeatSections.AnyAsync(s => s.VenueId == form.VenueId))
        {
            errors.Add(texts["This venue has no seating plan, so the event needs general admission."]);
        }

        return errors;
    }

    private bool IsEditable(Event ev) => ManagerEventRules.IsEditable(UtcNow).Compile()(ev);

    private IQueryable<Event> OwnEvents(string managerId) => db.Events.Where(e => e.ManagerId == managerId);

    private IQueryable<ManagerEventViewModel> ToViewModel(IQueryable<Event> events)
    {
        var now = UtcNow;
        var editableIds = db.Events.Where(ManagerEventRules.IsEditable(now)).Select(e => e.Id);

        return events.Select(e => new ManagerEventViewModel
        {
            Id = e.Id,
            Title = e.Title,
            StartDate = e.StartDate.AddHours(BakuTime.UtcOffsetHours),
            VenueName = e.Venue.Name,
            City = e.Venue.City,
            Status = e.Status,
            RejectionReason = e.RejectionReason,
            TicketsSold = e.TicketTypes.Sum(t => t.SoldCount),
            TotalTickets = e.TicketTypes.Sum(t => t.Quantity),
            CanEdit = editableIds.Contains(e.Id),
            CanCancel = e.Status != EventStatus.Cancelled && e.EndDate > now
        });
    }
}

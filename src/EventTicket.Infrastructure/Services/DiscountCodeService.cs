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

public class DiscountCodeService(AppDbContext db, TimeProvider timeProvider, IStringLocalizer<Texts> texts) : IDiscountCodeService
{
    private DateTime UtcNow => timeProvider.GetUtcNow().UtcDateTime;

    public async Task<EventDiscountCodesViewModel?> GetForEventAsync(string managerId, int eventId)
    {
        var ev = await GetEventAsync(managerId, eventId);
        if (ev is null)
        {
            return null;
        }

        var now = UtcNow;
        return new EventDiscountCodesViewModel
        {
            EventId = eventId,
            EventTitle = ev.Title,
            CanEdit = ev.CanEdit,
            Codes = await db.DiscountCodes
                .Where(d => d.EventId == eventId)
                .OrderBy(d => d.Code)
                .Select(d => new DiscountCodeViewModel
                {
                    Id = d.Id,
                    Code = d.Code,
                    Type = d.Type,
                    Value = d.Value,
                    TicketTypeName = d.TicketType!.Name,
                    UsedCount = d.UsedCount,
                    MaxUses = d.MaxUses,
                    TotalDiscount = d.Orders
                        .Where(o => o.Status == OrderStatus.Paid)
                        .SelectMany(o => o.Tickets)
                        .Sum(t => t.DiscountAmount),
                    ValidFrom = d.ValidFrom.AddHours(BakuTime.UtcOffsetHours),
                    ValidUntil = d.ValidUntil.AddHours(BakuTime.UtcOffsetHours),
                    IsActive = d.IsActive,
                    Status = !d.IsActive ? DiscountCodeStatus.Inactive
                        : now >= d.ValidUntil ? DiscountCodeStatus.Expired
                        : d.UsedCount >= d.MaxUses ? DiscountCodeStatus.UsedUp
                        : now < d.ValidFrom ? DiscountCodeStatus.Scheduled
                        : DiscountCodeStatus.Active
                })
                .ToListAsync()
        };
    }

    public async Task<DiscountCodeEditViewModel?> GetNewAsync(string managerId, int eventId)
    {
        var ev = await GetEventAsync(managerId, eventId);
        if (ev is null)
        {
            return null;
        }

        var now = BakuTime.FromUtc(UtcNow);
        return new DiscountCodeEditViewModel
        {
            EventId = eventId,
            EventTitle = ev.Title,
            CanEdit = ev.CanEdit,
            TicketTypes = await GetTicketTypesAsync(eventId),
            Form = new DiscountCodeFormViewModel
            {
                // The form has no seconds. Sales stop when the event starts.
                ValidFrom = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMinute)),
                ValidUntil = BakuTime.FromUtc(ev.StartDate)
            }
        };
    }

    public async Task<DiscountCodeEditViewModel?> GetForEditAsync(string managerId, int discountCodeId)
    {
        var code = await OwnCodes(managerId)
            .Where(d => d.Id == discountCodeId)
            .Select(d => new { Entity = d, HasOrders = d.Orders.Any() })
            .AsNoTracking()
            .SingleOrDefaultAsync();
        if (code is null || await GetEventAsync(managerId, code.Entity.EventId) is not { } ev)
        {
            return null;
        }

        return new DiscountCodeEditViewModel
        {
            Id = discountCodeId,
            EventId = code.Entity.EventId,
            EventTitle = ev.Title,
            UsedCount = code.Entity.UsedCount,
            HasOrders = code.HasOrders,
            CanEdit = ev.CanEdit,
            TicketTypes = await GetTicketTypesAsync(code.Entity.EventId),
            Form = new DiscountCodeFormViewModel
            {
                Code = code.Entity.Code,
                Type = code.Entity.Type,
                Value = code.Entity.Value,
                MaxUses = code.Entity.MaxUses,
                ValidFrom = BakuTime.FromUtc(code.Entity.ValidFrom),
                ValidUntil = BakuTime.FromUtc(code.Entity.ValidUntil),
                TicketTypeId = code.Entity.TicketTypeId
            }
        };
    }

    public async Task<OperationResult> CreateAsync(string managerId, int eventId, DiscountCodeFormViewModel form)
    {
        if (!await db.Events.AnyAsync(e => e.Id == eventId && e.ManagerId == managerId))
        {
            return OperationResult.NotFound();
        }

        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.LockEventAsync(eventId);

        if (await CheckFormAsync(eventId, discountCodeId: null, form) is { } error)
        {
            return OperationResult.Failure(error);
        }

        var code = new DiscountCode { EventId = eventId };
        Apply(code, form);
        db.DiscountCodes.Add(code);

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return OperationResult.Success();
    }

    public async Task<OperationResult> UpdateAsync(string managerId, int discountCodeId, DiscountCodeFormViewModel form)
    {
        if (await GetEventIdAsync(managerId, discountCodeId) is not { } eventId)
        {
            return OperationResult.NotFound();
        }

        // Purchases and refunds take the same lock, so the number of uses cannot change while it is checked here.
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.LockEventAsync(eventId);

        if (await CheckFormAsync(eventId, discountCodeId, form) is { } error)
        {
            return OperationResult.Failure(error);
        }

        var code = await db.DiscountCodes.SingleAsync(d => d.Id == discountCodeId);
        if (form.MaxUses < code.UsedCount)
        {
            return OperationResult.Failure(
                texts["The maximum cannot be lower than the {0} times the code was already used.", code.UsedCount]);
        }

        // Orders show the code they were bought with.
        if (Discounts.NormalizeCode(form.Code) != code.Code
            && await db.Orders.AnyAsync(o => o.DiscountCodeId == discountCodeId))
        {
            return OperationResult.Failure(texts["A code that has been used cannot be renamed. Add a new code instead."]);
        }

        Apply(code, form);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return OperationResult.Success();
    }

    public async Task<OperationResult> SetActiveAsync(string managerId, int discountCodeId, bool isActive)
    {
        if (await GetEventIdAsync(managerId, discountCodeId) is not { } eventId)
        {
            return OperationResult.NotFound();
        }

        // Waits for running purchases, so no order can use the code after this returns.
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.LockEventAsync(eventId);

        if (!await IsEditableAsync(eventId))
        {
            return OperationResult.Failure(ManagerEventRules.NotEditableMessage(texts));
        }

        await db.DiscountCodes
            .Where(d => d.Id == discountCodeId)
            .ExecuteUpdateAsync(s => s.SetProperty(d => d.IsActive, isActive));
        await transaction.CommitAsync();
        return OperationResult.Success();
    }

    /// <summary>The caller must hold the event lock.</summary>
    private async Task<string?> CheckFormAsync(int eventId, int? discountCodeId, DiscountCodeFormViewModel form)
    {
        if (!await IsEditableAsync(eventId))
        {
            return ManagerEventRules.NotEditableMessage(texts);
        }

        if (form.TicketTypeId is { } typeId && !await db.TicketTypes.AnyAsync(t => t.Id == typeId && t.EventId == eventId))
        {
            return texts["The selected ticket type does not exist."];
        }

        var code = Discounts.NormalizeCode(form.Code);
        return await db.DiscountCodes.AnyAsync(d => d.EventId == eventId && d.Code == code && d.Id != discountCodeId)
            ? texts["This event already has a discount code with this name."].Value
            : null;
    }

    private static void Apply(DiscountCode code, DiscountCodeFormViewModel form)
    {
        code.Code = Discounts.NormalizeCode(form.Code)!;
        code.Type = form.Type!.Value;
        code.Value = form.Value!.Value;
        code.MaxUses = form.MaxUses!.Value;
        code.ValidFrom = BakuTime.ToUtc(form.ValidFrom!.Value);
        code.ValidUntil = BakuTime.ToUtc(form.ValidUntil!.Value);
        code.TicketTypeId = form.TicketTypeId;
    }

    private async Task<EventInfo?> GetEventAsync(string managerId, int eventId)
    {
        var canEdit = await IsEditableAsync(eventId);
        return await db.Events
            .Where(e => e.Id == eventId && e.ManagerId == managerId)
            .Select(e => new EventInfo(e.Title, e.StartDate, canEdit))
            .SingleOrDefaultAsync();
    }

    private Task<bool> IsEditableAsync(int eventId) =>
        db.Events.Where(ManagerEventRules.IsEditable(UtcNow)).AnyAsync(e => e.Id == eventId);

    private async Task<IReadOnlyList<TicketTypeOption>> GetTicketTypesAsync(int eventId) =>
        await db.TicketTypes
            .Where(t => t.EventId == eventId)
            .OrderBy(t => t.Price)
            .Select(t => new TicketTypeOption(t.Id, t.Name))
            .ToListAsync();

    private Task<int?> GetEventIdAsync(string managerId, int discountCodeId) =>
        OwnCodes(managerId).Where(d => d.Id == discountCodeId).Select(d => (int?)d.EventId).SingleOrDefaultAsync();

    private IQueryable<DiscountCode> OwnCodes(string managerId) =>
        db.DiscountCodes.Where(d => d.Event.ManagerId == managerId);

    private record EventInfo(string Title, DateTime StartDate, bool CanEdit);
}

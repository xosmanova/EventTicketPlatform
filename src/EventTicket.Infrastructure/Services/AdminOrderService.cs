using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Infrastructure.Services;

public class AdminOrderService(AppDbContext db) : IAdminOrderService
{
    private const int PageSize = 20;

    public Task<PagedResult<AdminOrderViewModel>> GetOrdersAsync(OrderFilterViewModel filter)
    {
        var orders = db.Orders.AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var search = filter.Search.Trim();
            int? orderId = int.TryParse(search.TrimStart('#'), out var number) ? number : null;
            orders = orders.Where(o =>
                o.Id == orderId || o.User.FullName.Contains(search) || o.User.Email!.Contains(search));
        }

        if (filter.Status is { } status)
        {
            orders = orders.Where(o => o.Status == status);
        }

        // The first and last supported dates are skipped because converting them to UTC would overflow.
        if (filter.From is { } from && from > DateOnly.MinValue)
        {
            var start = BakuTime.StartOfDayUtc(from);
            orders = orders.Where(o => o.CreatedAt >= start);
        }

        if (filter.To is { } to && to < DateOnly.MaxValue)
        {
            var end = BakuTime.StartOfDayUtc(to.AddDays(1));
            orders = orders.Where(o => o.CreatedAt < end);
        }

        return orders
            .OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id)
            .Select(o => new AdminOrderViewModel
            {
                Id = o.Id,
                CustomerName = o.User.FullName,
                CustomerEmail = o.User.Email,
                EventTitle = o.Tickets.Select(t => t.TicketType.Event.Title).FirstOrDefault(),
                TicketCount = o.Tickets.Count,
                TotalPrice = o.TotalPrice,
                Status = o.Status,
                CreatedAt = o.CreatedAt.AddHours(BakuTime.UtcOffsetHours)
            })
            .ToPagedResultAsync(filter.PageNumber, PageSize);
    }

    public async Task<AdminOrderDetailsViewModel?> GetDetailsAsync(int orderId) =>
        await db.Orders
            .Where(o => o.Id == orderId)
            .Select(o => new AdminOrderDetailsViewModel
            {
                Id = o.Id,
                CustomerName = o.User.FullName,
                CustomerEmail = o.User.Email,
                TotalPrice = o.TotalPrice,
                Status = o.Status,
                CreatedAt = o.CreatedAt.AddHours(BakuTime.UtcOffsetHours),
                DiscountCode = o.DiscountCode!.Code,
                Tickets = o.Tickets
                    .OrderBy(t => t.Id)
                    .Select(t => new AdminOrderTicketViewModel
                    {
                        EventId = t.TicketType.EventId,
                        EventTitle = t.TicketType.Event.Title,
                        TicketTypeName = t.TicketType.Name,
                        UnitPrice = t.UnitPrice,
                        DiscountAmount = t.DiscountAmount,
                        Code = t.Code,
                        CheckedInAt = t.CheckedInAt == null
                            ? null
                            : t.CheckedInAt.Value.AddHours(BakuTime.UtcOffsetHours)
                    })
                    .ToList()
            })
            .SingleOrDefaultAsync();

    public async Task<OperationResult> RefundAsync(int orderId)
    {
        if (!await db.Orders.AnyAsync(o => o.Id == orderId))
        {
            return OperationResult.NotFound();
        }

        var eventIds = await db.Tickets
            .Where(t => t.OrderId == orderId)
            .Select(t => t.TicketType.EventId)
            .Distinct()
            .OrderBy(id => id)
            .ToListAsync();

        await using var transaction = await db.Database.BeginTransactionAsync();

        // An order has tickets for one event today; locking in id order keeps this safe if that changes.
        foreach (var eventId in eventIds)
        {
            await db.LockEventAsync(eventId);
        }

        if (await db.RefundPaidOrdersAsync(db.Orders.Where(o => o.Id == orderId)) == 0)
        {
            return OperationResult.Failure("Only paid orders can be refunded.");
        }

        await transaction.CommitAsync();
        return OperationResult.Success();
    }
}

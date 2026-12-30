using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.Resources;
using EventTicket.Application.ViewModels;
using EventTicket.Infrastructure.Data;
using EventTicket.Infrastructure.Email;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace EventTicket.Infrastructure.Services;

public class AdminOrderService(
    AppDbContext db,
    EmailNotifications emails,
    IRealtimeNotifier realtime,
    IStringLocalizer<Texts> texts)
    : IAdminOrderService
{
    private const int PageSize = 20;

    public Task<PagedResult<AdminOrderViewModel>> GetOrdersAsync(OrderFilterViewModel filter) =>
        db.Orders
            .Filter(filter)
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
                        Seat = t.SeatSection == null
                            ? null
                            : new SeatLabel(t.SeatSection, t.SeatRow!, t.SeatNumber!.Value),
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
            return OperationResult.Failure(texts["Only paid orders can be refunded."]);
        }

        await transaction.CommitAsync();
        foreach (var eventId in eventIds)
        {
            realtime.TicketsChanged(eventId);
        }

        await emails.OrderRefundedAsync(orderId);
        return OperationResult.Success();
    }
}

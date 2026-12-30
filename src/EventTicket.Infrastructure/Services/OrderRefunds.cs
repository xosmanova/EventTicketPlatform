using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Infrastructure.Services;

internal static class OrderRefunds
{
    /// <summary>
    /// The only place where orders are refunded. Refunds those of the given orders that are paid and returns how many.
    /// Tickets are only valid while their order is paid, so they stop working right away.
    /// The caller must have a transaction open and hold the lock of the orders' event.
    /// </summary>
    public static async Task<int> RefundPaidOrdersAsync(this AppDbContext db, IQueryable<Order> orders)
    {
        var paidOrderIds = orders.Where(o => o.Status == OrderStatus.Paid).Select(o => o.Id);

        // Must run before the status changes, because SoldCount only includes tickets of paid orders.
        await db.TicketTypes
            .Where(t => t.Tickets.Any(k => paidOrderIds.Contains(k.OrderId)))
            .ExecuteUpdateAsync(s => s.SetProperty(
                t => t.SoldCount,
                t => t.SoldCount - t.Tickets.Count(k => paidOrderIds.Contains(k.OrderId))));

        // Gives the uses back. UsedCount only includes paid orders, so this must run first too.
        await db.DiscountCodes
            .Where(d => d.Orders.Any(o => paidOrderIds.Contains(o.Id)))
            .ExecuteUpdateAsync(s => s.SetProperty(
                d => d.UsedCount,
                d => d.UsedCount - d.Orders.Count(o => paidOrderIds.Contains(o.Id))));

        // Everybody can buy the seats again. The tickets keep the names of their seats.
        await db.SoldSeats.Where(s => paidOrderIds.Contains(s.Ticket.OrderId)).ExecuteDeleteAsync();

        return await orders
            .Where(o => o.Status == OrderStatus.Paid)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, OrderStatus.Refunded));
    }
}

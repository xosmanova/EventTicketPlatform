using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Infrastructure.Services;

public class AdminDashboardService(AppDbContext db, TimeProvider timeProvider) : IAdminDashboardService
{
    private const int ChartDays = 30;

    public async Task<AdminDashboardViewModel> GetDashboardAsync()
    {
        var statusCounts = await db.Events
            .GroupBy(e => e.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Status, g => g.Count);

        return new AdminDashboardViewModel
        {
            UserCount = await db.Users.CountAsync(),
            // SoldCount only counts tickets of paid orders.
            TicketsSold = await db.TicketTypes.SumAsync(t => t.SoldCount),
            Revenue = await db.Tickets
                .Where(t => t.Order.Status == OrderStatus.Paid)
                .SumAsync(t => t.UnitPrice - t.DiscountAmount),
            EventsByStatus = Enum.GetValues<EventStatus>()
                .Select(status => new EventStatusCount(status, statusCounts.GetValueOrDefault(status)))
                .ToList(),
            DailySales = await GetDailySalesAsync()
        };
    }

    private async Task<IReadOnlyList<DailySales>> GetDailySalesAsync()
    {
        var today = DateOnly.FromDateTime(BakuTime.FromUtc(timeProvider.GetUtcNow().UtcDateTime));
        var firstDay = today.AddDays(1 - ChartDays);
        var from = BakuTime.StartOfDayUtc(firstDay);

        var sales = await db.Orders
            .Where(o => o.Status == OrderStatus.Paid && o.CreatedAt >= from)
            .Select(o => new
            {
                Day = o.CreatedAt.AddHours(BakuTime.UtcOffsetHours).Date,
                o.TotalPrice,
                Tickets = o.Tickets.Count
            })
            .GroupBy(o => o.Day)
            .Select(g => new { Day = g.Key, Revenue = g.Sum(o => o.TotalPrice), Tickets = g.Sum(o => o.Tickets) })
            .ToDictionaryAsync(g => DateOnly.FromDateTime(g.Day));

        return Enumerable.Range(0, ChartDays)
            .Select(offset => firstDay.AddDays(offset))
            .Select(day => sales.TryGetValue(day, out var sale)
                ? new DailySales(day, sale.Revenue, sale.Tickets)
                : new DailySales(day, 0, 0))
            .ToList();
    }
}

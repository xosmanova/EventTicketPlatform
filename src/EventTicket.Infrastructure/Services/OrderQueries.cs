using EventTicket.Application.Common;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Entities;

namespace EventTicket.Infrastructure.Services;

internal static class OrderQueries
{
    /// <summary>The filter of the admin's order list, newest order first. The list and its export share it.</summary>
    public static IQueryable<Order> Filter(this IQueryable<Order> orders, OrderFilterViewModel filter)
    {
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

        return orders.OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id);
    }
}

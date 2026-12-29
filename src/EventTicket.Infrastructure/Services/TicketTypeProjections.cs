using System.Linq.Expressions;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;

namespace EventTicket.Infrastructure.Services;

internal static class TicketTypeProjections
{
    /// <summary>The revenue is what buyers really paid, so it does not follow later price changes.</summary>
    public static readonly Expression<Func<TicketType, ManagerTicketTypeViewModel>> WithSales = t =>
        new ManagerTicketTypeViewModel
        {
            Id = t.Id,
            Name = t.Name,
            Price = t.Price,
            Quantity = t.Quantity,
            SoldCount = t.SoldCount,
            Revenue = t.Tickets
                .Where(k => k.Order.Status == OrderStatus.Paid)
                .Sum(k => k.UnitPrice - k.DiscountAmount)
        };
}

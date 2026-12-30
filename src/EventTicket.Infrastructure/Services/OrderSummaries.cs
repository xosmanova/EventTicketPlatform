using EventTicket.Application.Common;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Entities;

namespace EventTicket.Infrastructure.Services;

internal static class OrderSummaries
{
    /// <summary>The content of order emails and ticket PDFs. An order only has tickets for one event.</summary>
    public static IQueryable<OrderSummaryViewModel> ToSummary(this IQueryable<Order> orders) =>
        from order in orders
        let ev = order.Tickets.Select(t => t.TicketType.Event).First()
        select new OrderSummaryViewModel
        {
            OrderId = order.Id,
            CreatedAt = order.CreatedAt.AddHours(BakuTime.UtcOffsetHours),
            CustomerName = order.User.FullName,
            CustomerEmail = order.User.Email!,
            Language = order.User.PreferredLanguage,
            EventTitle = ev.Title,
            StartDate = ev.StartDate.AddHours(BakuTime.UtcOffsetHours),
            EndDate = ev.EndDate.AddHours(BakuTime.UtcOffsetHours),
            VenueName = ev.Venue.Name,
            Address = ev.Venue.Address,
            City = ev.Venue.City,
            TotalPrice = order.TotalPrice,
            DiscountCode = order.DiscountCode!.Code,
            Tickets = order.Tickets
                .OrderBy(t => t.Id)
                .Select(t => new OrderSummaryTicket(
                    t.Code, t.TicketType.Name, t.UnitPrice, t.DiscountAmount,
                    t.SeatSection == null ? null : new SeatLabel(t.SeatSection, t.SeatRow!, t.SeatNumber!.Value)))
                .ToList()
        };
}

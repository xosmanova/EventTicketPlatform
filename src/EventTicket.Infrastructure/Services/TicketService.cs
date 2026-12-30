using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Infrastructure.Services;

public class TicketService(AppDbContext db, IQrCodeService qrCodeService, TimeProvider timeProvider) : ITicketService
{
    public async Task<MyTicketsViewModel> GetMyTicketsAsync(string userId)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;

        var tickets = await db.Tickets
            .Where(t => t.Order.UserId == userId
                && (t.Order.Status == OrderStatus.Paid || t.Order.Status == OrderStatus.Refunded))
            .OrderBy(t => t.Id)
            .Select(t => new
            {
                t.Code,
                t.IsCheckedIn,
                IsRefunded = t.Order.Status == OrderStatus.Refunded,
                TicketTypeName = t.TicketType.Name,
                Seat = t.SeatSection == null ? null : new SeatLabel(t.SeatSection, t.SeatRow!, t.SeatNumber!.Value),
                t.OrderId,
                t.UnitPrice,
                t.DiscountAmount,
                DiscountCode = (string?)t.Order.DiscountCode!.Code,
                t.TicketType.EventId,
                t.TicketType.Event.Title,
                t.TicketType.Event.StartDate,
                t.TicketType.Event.EndDate,
                IsEventApproved = t.TicketType.Event.Status == EventStatus.Approved,
                IsEventCancelled = t.TicketType.Event.Status == EventStatus.Cancelled,
                VenueName = t.TicketType.Event.Venue.Name,
                t.TicketType.Event.Venue.Address,
                t.TicketType.Event.Venue.City
            })
            .ToListAsync();

        var validEvents = tickets
            .Where(t => !t.IsRefunded && !t.IsEventCancelled)
            .GroupBy(t => t.EventId)
            .Select(group =>
            {
                var ev = group.First();
                return new MyEventTicketsViewModel
                {
                    EventId = ev.EventId,
                    Title = ev.Title,
                    StartDate = BakuTime.FromUtc(ev.StartDate),
                    EndDate = BakuTime.FromUtc(ev.EndDate),
                    VenueName = ev.VenueName,
                    Address = ev.Address,
                    City = ev.City,
                    IsPast = ev.EndDate <= now,
                    CanReview = ev.EndDate <= now && ev.IsEventApproved,
                    OrderIds = group.Select(t => t.OrderId).Distinct().ToList(),
                    Tickets = group.Select(t => new MyTicketViewModel
                    {
                        Code = t.Code,
                        TicketTypeName = t.TicketTypeName,
                        Seat = t.Seat,
                        UnitPrice = t.UnitPrice,
                        DiscountAmount = t.DiscountAmount,
                        IsCheckedIn = t.IsCheckedIn,
                        QrCodeDataUri = qrCodeService.GenerateDataUri(t.Code)
                    }).ToList(),
                    Discounts = GetDiscounts(group.Select(t => (t.OrderId, t.DiscountCode, t.UnitPrice, t.DiscountAmount)))
                };
            })
            .ToList();

        var invalidEvents = tickets
            .Where(t => t.IsRefunded || t.IsEventCancelled)
            .GroupBy(t => t.EventId)
            .Select(group =>
            {
                var ev = group.First();
                return new MyInvalidTicketsViewModel
                {
                    Title = ev.Title,
                    StartDate = BakuTime.FromUtc(ev.StartDate),
                    VenueName = ev.VenueName,
                    City = ev.City,
                    IsEventCancelled = ev.IsEventCancelled,
                    Lines = group
                        .GroupBy(t => new { t.TicketTypeName, PaidPrice = t.UnitPrice - t.DiscountAmount, t.IsRefunded })
                        .Select(g => new InvalidTicketLine(g.Key.TicketTypeName, g.Key.PaidPrice, g.Count(), g.Key.IsRefunded))
                        .ToList(),
                    Discounts = GetDiscounts(group.Select(t => (t.OrderId, t.DiscountCode, t.UnitPrice, t.DiscountAmount)))
                };
            });

        return new MyTicketsViewModel
        {
            ValidTickets =
            [
                .. validEvents.Where(e => !e.IsPast).OrderBy(e => e.StartDate),
                .. validEvents.Where(e => e.IsPast).OrderByDescending(e => e.StartDate)
            ],
            InvalidTickets = invalidEvents.OrderByDescending(e => e.StartDate).ToList()
        };
    }

    /// <summary>One line for every order that was bought with a discount code.</summary>
    private static List<OrderDiscountViewModel> GetDiscounts(
        IEnumerable<(int OrderId, string? Code, decimal UnitPrice, decimal Discount)> tickets) =>
        tickets
            .Where(t => t.Code is not null)
            .GroupBy(t => (t.OrderId, t.Code))
            .Select(order => new OrderDiscountViewModel(
                order.Key.OrderId, order.Key.Code!, order.Sum(t => t.Discount), order.Sum(t => t.UnitPrice - t.Discount)))
            .ToList();
}

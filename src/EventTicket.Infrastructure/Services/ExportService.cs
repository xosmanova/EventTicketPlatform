using EventTicket.Application.Common;
using EventTicket.Application.Exports;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Data;
using EventTicket.Infrastructure.Exports;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Infrastructure.Services;

public class ExportService(AppDbContext db, TimeProvider timeProvider) : IExportService
{
    public async Task<ExportFile?> ExportAttendeesAsync(string managerId, int eventId, ExportFormat format)
    {
        var title = await db.Events
            .Where(e => e.Id == eventId && e.ManagerId == managerId)
            .Select(e => e.Title)
            .SingleOrDefaultAsync();
        if (title is null)
        {
            return null;
        }

        // The same tickets in the same order as on the sales page.
        var tickets = await db.Tickets
            .Where(t => t.TicketType.EventId == eventId && t.Order.Status == OrderStatus.Paid)
            .OrderBy(t => t.Order.User.FullName).ThenBy(t => t.Id)
            .Select(t => new
            {
                t.Code,
                t.Order.User.FullName,
                t.Order.User.Email,
                TicketType = t.TicketType.Name,
                PricePaid = t.UnitPrice - t.DiscountAmount,
                DiscountCode = (string?)t.Order.DiscountCode!.Code,
                OrderedAt = t.Order.CreatedAt,
                t.IsCheckedIn,
                t.CheckedInAt
            })
            .ToListAsync();

        return CreateFile($"attendees-{title}", format, new ExportTable(
            "Attendees",
            [
                "Ticket code", "Attendee", "Email", "Ticket type", "Price paid (AZN)", "Discount code", "Order date",
                "Checked in", "Check-in time"
            ],
            tickets
                .Select(t => new object?[]
                {
                    t.Code, t.FullName, t.Email, t.TicketType, t.PricePaid, t.DiscountCode,
                    BakuTime.FromUtc(t.OrderedAt), t.IsCheckedIn, ToBakuTime(t.CheckedInAt)
                })
                .ToList()));
    }

    public async Task<ExportFile> ExportOrdersAsync(OrderFilterViewModel filter, ExportFormat format)
    {
        var orders = await db.Orders
            .Filter(filter)
            .Select(o => new
            {
                o.Id,
                o.User.FullName,
                o.User.Email,
                EventTitle = o.Tickets.Select(t => t.TicketType.Event.Title).FirstOrDefault(),
                TicketCount = o.Tickets.Count,
                Discount = o.Tickets.Sum(t => t.DiscountAmount),
                DiscountCode = (string?)o.DiscountCode!.Code,
                o.TotalPrice,
                o.Status,
                o.CreatedAt
            })
            .ToListAsync();

        return CreateFile("orders", format, new ExportTable(
            "Orders",
            [
                "Order", "Customer", "Email", "Event", "Tickets", "Discount (AZN)", "Discount code", "Total paid (AZN)",
                "Status", "Order date"
            ],
            orders
                .Select(o => new object?[]
                {
                    o.Id, o.FullName, o.Email, o.EventTitle, o.TicketCount, o.Discount, o.DiscountCode, o.TotalPrice,
                    o.Status.ToString(), BakuTime.FromUtc(o.CreatedAt)
                })
                .ToList()));
    }

    public async Task<ExportFile> ExportEventsAsync(EventStatus? status, ExportFormat format)
    {
        var events = await db.Events
            .Where(e => status == null || e.Status == status)
            .OrderByDescending(e => e.StartDate).ThenBy(e => e.Id)
            .Select(e => new
            {
                e.Id,
                e.Title,
                Category = e.Category.Name,
                e.Manager.FullName,
                e.Manager.Email,
                Venue = e.Venue.Name,
                e.Venue.City,
                e.StartDate,
                e.EndDate,
                e.Status,
                Sold = e.TicketTypes.Sum(t => t.SoldCount),
                Total = e.TicketTypes.Sum(t => t.Quantity),
                Revenue = e.TicketTypes
                    .SelectMany(t => t.Tickets)
                    .Where(t => t.Order.Status == OrderStatus.Paid)
                    .Sum(t => t.UnitPrice - t.DiscountAmount)
            })
            .ToListAsync();

        return CreateFile("events", format, new ExportTable(
            "Events",
            [
                "Id", "Title", "Category", "Manager", "Manager email", "Venue", "City", "Starts", "Ends", "Status",
                "Tickets sold", "Total tickets", "Revenue (AZN)"
            ],
            events
                .Select(e => new object?[]
                {
                    e.Id, e.Title, e.Category, e.FullName, e.Email, e.Venue, e.City, BakuTime.FromUtc(e.StartDate),
                    BakuTime.FromUtc(e.EndDate), e.Status.ToString(), e.Sold, e.Total, e.Revenue
                })
                .ToList()));
    }

    private ExportFile CreateFile(string name, ExportFormat format, ExportTable table)
    {
        var today = DateOnly.FromDateTime(BakuTime.FromUtc(timeProvider.GetUtcNow().UtcDateTime));
        var fileName = ExportFileName.Create(name, today, format);

        return format == ExportFormat.Csv
            ? new ExportFile(CsvWriter.Write(table), "text/csv; charset=utf-8", fileName)
            : new ExportFile(
                ExcelWriter.Write(table),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                fileName);
    }

    private static DateTime? ToBakuTime(DateTime? utc) => utc is { } value ? BakuTime.FromUtc(value) : null;
}

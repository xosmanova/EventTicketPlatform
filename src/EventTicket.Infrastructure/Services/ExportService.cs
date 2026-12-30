using EventTicket.Application.Common;
using EventTicket.Application.Exports;
using EventTicket.Application.Interfaces;
using EventTicket.Application.Resources;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Data;
using EventTicket.Infrastructure.Exports;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace EventTicket.Infrastructure.Services;

public class ExportService(AppDbContext db, TimeProvider timeProvider, IStringLocalizer<Texts> texts) : IExportService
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
                t.CheckedInAt,
                t.SeatSection,
                t.SeatRow,
                t.SeatNumber
            })
            .ToListAsync();

        return CreateFile($"attendees-{title}", format, new ExportTable(
            texts["Attendees"],
            [
                texts["Ticket code"], texts["Attendee"], texts["Email"], texts["Ticket type"],
                texts["Price paid (AZN)"], texts["Discount code"], texts["Order date"], texts["Checked in"],
                texts["Check-in time"], texts["Section"], texts["Row"], texts["Seat"]
            ],
            tickets
                .Select(t => new object?[]
                {
                    t.Code, t.FullName, t.Email, t.TicketType, t.PricePaid, t.DiscountCode,
                    BakuTime.FromUtc(t.OrderedAt), texts[t.IsCheckedIn ? "Yes" : "No"].Value, ToBakuTime(t.CheckedInAt),
                    t.SeatSection, t.SeatRow, t.SeatNumber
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
                o.CreatedAt,
                Seats = o.Tickets
                    .Where(t => t.SeatSection != null)
                    .OrderBy(t => t.Id)
                    .Select(t => new SeatLabel(t.SeatSection!, t.SeatRow!, t.SeatNumber!.Value))
                    .ToList()
            })
            .ToListAsync();

        return CreateFile("orders", format, new ExportTable(
            texts["Orders"],
            [
                texts["Order"], texts["Customer"], texts["Email"], texts["Event"], texts["Tickets"],
                texts["Discount (AZN)"], texts["Discount code"], texts["Total paid (AZN)"], texts["Status"],
                texts["Order date"], texts["Seats"]
            ],
            orders
                .Select(o => new object?[]
                {
                    o.Id, o.FullName, o.Email, o.EventTitle, o.TicketCount, o.Discount, o.DiscountCode, o.TotalPrice,
                    texts.Name(o.Status), BakuTime.FromUtc(o.CreatedAt),
                    string.Join("; ", o.Seats.Select(texts.Seat))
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
            texts["Events"],
            [
                texts["Id"], texts["Title"], texts["Category"], texts["Manager"], texts["Manager email"],
                texts["Venue"], texts["City"], texts["Starts"], texts["Ends"], texts["Status"],
                texts["Tickets sold"], texts["Total tickets"], texts["Revenue (AZN)"]
            ],
            events
                .Select(e => new object?[]
                {
                    e.Id, e.Title, e.Category, e.FullName, e.Email, e.Venue, e.City, BakuTime.FromUtc(e.StartDate),
                    BakuTime.FromUtc(e.EndDate), texts.Name(e.Status), e.Sold, e.Total, e.Revenue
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

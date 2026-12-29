using System.Globalization;
using EventTicket.Application.Emails;
using EventTicket.Application.Exports;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Data;
using EventTicket.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using QuestPDF;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace EventTicket.Infrastructure.Pdf;

public class TicketPdfService(AppDbContext db, IQrCodeService qrCodeService) : ITicketPdfService
{
    private const string Accent = "#4338ca";
    private const string Muted = "#5c636a";
    private const string Border = "#d1d5db";

    static TicketPdfService()
    {
        // Free for individuals and for companies with less than 1 million USD revenue a year.
        Settings.License = LicenseType.Community;

        // The font inside QuestPDF has all Azerbaijani letters, so the file looks the same on every server.
        Settings.UseSystemFonts = false;

        // An emoji in a title is shown as an empty box. By default, it would make the whole file fail.
        Settings.ThrowOnMissingTextGlyphs = false;
    }

    public async Task<ExportFile?> GetForOrderAsync(string userId, int orderId)
    {
        var order = await db.Orders
            .Where(o => o.Id == orderId
                && o.UserId == userId
                && o.Status == OrderStatus.Paid
                && o.Tickets.Any()
                && !o.Tickets.Any(t => t.TicketType.Event.Status == EventStatus.Cancelled))
            .ToSummary()
            .SingleOrDefaultAsync();

        return order is null ? null : Create(order);
    }

    public ExportFile Create(OrderSummaryViewModel order)
    {
        var document = Document.Create(container => container.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(40);
            page.DefaultTextStyle(style => style.FontSize(11));

            page.Header().PaddingBottom(16).Row(row =>
            {
                row.RelativeItem().Text(EmailLayout.SiteName).FontSize(18).Bold().FontColor(Accent);
                row.AutoItem().AlignBottom().Text($"Order #{order.OrderId}").FontColor(Muted);
            });
            page.Content().Column(column =>
            {
                column.Spacing(14);
                column.Item().Element(item => ShowOrder(item, order));
                for (var i = 0; i < order.Tickets.Count; i++)
                {
                    var (ticket, number) = (order.Tickets[i], i + 1);
                    // A ticket is never split over two pages.
                    column.Item().ShowEntire().Element(item => ShowTicket(item, order, ticket, number));
                }
            });
            page.Footer().AlignCenter().Text(text =>
            {
                text.DefaultTextStyle(style => style.FontSize(9).FontColor(Muted));
                text.Span("Each QR code lets one person in once. Page ");
                text.CurrentPageNumber();
                text.Span(" of ");
                text.TotalPages();
            });
        })).WithMetadata(new DocumentMetadata { Title = $"Tickets of order #{order.OrderId}", Author = EmailLayout.SiteName });

        return new ExportFile(document.GeneratePdf(), "application/pdf", $"tickets-order-{order.OrderId}.pdf");
    }

    private static void ShowOrder(IContainer container, OrderSummaryViewModel order) => container.Column(column =>
    {
        column.Spacing(3);
        column.Item().Text(order.EventTitle).FontSize(20).Bold();
        column.Item().Text(FormatDates(order));
        column.Item().Text($"{order.VenueName}, {order.Address}, {order.City}").FontColor(Muted);
        column.Item().PaddingTop(6).Text($"{order.CustomerName} · bought on {Format(order.CreatedAt, "d MMM yyyy")}").FontColor(Muted);
        if (order.DiscountCode is not null)
        {
            column.Item().Text($"Discount code {order.DiscountCode}: -{Money(order.Discount)}");
        }

        column.Item().Text($"Price paid: {Money(order.TotalPrice)}").Bold();
    });

    private void ShowTicket(IContainer container, OrderSummaryViewModel order, OrderSummaryTicket ticket, int number) =>
        container.Border(1).BorderColor(Border).Padding(14).Row(row =>
        {
            row.Spacing(18);
            row.ConstantItem(130).Image(qrCodeService.GeneratePng(ticket.Code));
            row.RelativeItem().Column(column =>
            {
                column.Spacing(4);
                column.Item().Text($"Ticket {number} of {order.Tickets.Count}").FontSize(9).FontColor(Muted);
                column.Item().Text(ticket.TicketTypeName).FontSize(15).Bold();
                column.Item().Text(order.EventTitle);
                column.Item().Text(FormatDates(order)).FontColor(Muted);
                column.Item().Text(text =>
                {
                    text.Span($"Price paid: {Money(ticket.PaidPrice)}");
                    if (ticket.DiscountAmount > 0)
                    {
                        text.Span($" (instead of {Money(ticket.UnitPrice)})").FontColor(Muted);
                    }
                });
                column.Item().Text(ticket.Code).FontSize(9).FontColor(Muted);
            });
        });

    private static string FormatDates(OrderSummaryViewModel order) =>
        $"{Format(order.StartDate, "d MMM yyyy, HH:mm")} – " +
        Format(order.EndDate, order.StartDate.Date == order.EndDate.Date ? "HH:mm" : "d MMM yyyy, HH:mm");

    private static string Format(DateTime date, string format) => date.ToString(format, CultureInfo.InvariantCulture);

    private static string Money(decimal amount) => $"{amount.ToString("N2", CultureInfo.InvariantCulture)} AZN";
}

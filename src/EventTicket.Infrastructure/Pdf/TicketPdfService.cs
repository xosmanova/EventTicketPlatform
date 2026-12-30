using EventTicket.Application.Common;
using EventTicket.Application.Emails;
using EventTicket.Application.Exports;
using EventTicket.Application.Interfaces;
using EventTicket.Application.Resources;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Data;
using EventTicket.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using QuestPDF;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace EventTicket.Infrastructure.Pdf;

public class TicketPdfService(AppDbContext db, IQrCodeService qrCodeService, IStringLocalizer<Texts> texts) : ITicketPdfService
{
    private const string Accent = "#4338ca";
    private const string Muted = "#5c636a";
    private const string Border = "#d1d5db";

    static TicketPdfService()
    {
        // Free for individuals and for companies with less than 1 million USD revenue a year.
        Settings.License = LicenseType.Community;

        // The font inside QuestPDF has all Azerbaijani and Russian letters, so the file looks the same on every server.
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
        // The buyer's language, also when somebody else makes the request.
        using var _ = CurrentLanguage.Use(order.Language);

        var document = Document.Create(container => container.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(40);
            page.DefaultTextStyle(style => style.FontSize(11));

            page.Header().PaddingBottom(16).Row(row =>
            {
                row.RelativeItem().Text(EmailLayout.SiteName).FontSize(18).Bold().FontColor(Accent);
                row.AutoItem().AlignBottom().Text(texts["Order #{0}", order.OrderId].Value).FontColor(Muted);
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
                text.Span($"{texts["Each QR code lets one person in once."]} · ");
                text.CurrentPageNumber();
                text.Span(" / ");
                text.TotalPages();
            });
        })).WithMetadata(new DocumentMetadata { Title = texts["Tickets of order #{0}", order.OrderId], Author = EmailLayout.SiteName });

        return new ExportFile(document.GeneratePdf(), "application/pdf", $"tickets-order-{order.OrderId}.pdf");
    }

    private void ShowOrder(IContainer container, OrderSummaryViewModel order) => container.Column(column =>
    {
        column.Spacing(3);
        column.Item().Text(order.EventTitle).FontSize(20).Bold();
        column.Item().Text(FormatDates(order));
        column.Item().Text($"{order.VenueName}, {order.Address}, {order.City}").FontColor(Muted);
        column.Item().PaddingTop(6).Text($"{order.CustomerName} · {texts["bought on {0}", order.CreatedAt.ToString("d MMM yyyy")]}").FontColor(Muted);
        if (order.DiscountCode is not null)
        {
            column.Item().Text($"{texts["Discount code {0}", order.DiscountCode]}: -{order.Discount.ToAzn()}");
        }

        column.Item().Text($"{texts["Price paid"]}: {order.TotalPrice.ToAzn()}").Bold();
    });

    private void ShowTicket(IContainer container, OrderSummaryViewModel order, OrderSummaryTicket ticket, int number) =>
        container.Border(1).BorderColor(Border).Padding(14).Row(row =>
        {
            row.Spacing(18);
            row.ConstantItem(130).Image(qrCodeService.GeneratePng(ticket.Code));
            row.RelativeItem().Column(column =>
            {
                column.Spacing(4);
                column.Item().Text(texts["Ticket {0} of {1}", number, order.Tickets.Count].Value).FontSize(9).FontColor(Muted);
                column.Item().Text(ticket.TicketTypeName).FontSize(15).Bold();
                if (ticket.Seat is { } seat)
                {
                    column.Item().Text(texts.Seat(seat)).FontSize(13).Bold().FontColor(Accent);
                }

                column.Item().Text(order.EventTitle);
                column.Item().Text(FormatDates(order)).FontColor(Muted);
                column.Item().Text(text =>
                {
                    text.Span($"{texts["Price paid"]}: {ticket.PaidPrice.ToAzn()}");
                    if (ticket.DiscountAmount > 0)
                    {
                        text.Span($" ({texts["instead of {0}", ticket.UnitPrice.ToAzn()]})").FontColor(Muted);
                    }
                });
                column.Item().Text(ticket.Code).FontSize(9).FontColor(Muted);
            });
        });

    private static string FormatDates(OrderSummaryViewModel order) =>
        $"{order.StartDate:d MMM yyyy, HH:mm} – " +
        order.EndDate.ToString(order.StartDate.Date == order.EndDate.Date ? "HH:mm" : "d MMM yyyy, HH:mm");
}

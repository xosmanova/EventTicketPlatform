using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.Resources;
using EventTicket.Application.ViewModels;
using Microsoft.Extensions.Localization;

namespace EventTicket.Application.Emails;

/// <summary>
/// The texts of all emails. Every email is in the language of the person who gets it, which is often not the one
/// of the current request.
/// </summary>
public class EmailTemplates(IAppLinks links, IStringLocalizer<Texts> texts)
{
    private string AccountFooter => texts["You get this email because someone used this address on EventTicket."];
    private string OrderFooter => texts["You get this email because you bought tickets on EventTicket."];
    private string ManagerFooter => texts["You get this email because you manage this event on EventTicket."];

    // The address is not confirmed yet and could belong to somebody else, so this email does not repeat
    // the name from the form. Otherwise strangers could use it to send their own text to any address.
    public EmailMessage ConfirmEmail(string to, string language, string userId, string token)
    {
        using var _ = CurrentLanguage.Use(language);
        return Create(
            to, texts["Confirm your email address"], AccountFooter,
            new EmailBlock.Paragraph(texts["Welcome to EventTicket! Confirm your email address to start buying tickets."]),
            Button(texts["Confirm email address"], links.ConfirmEmail(userId, token)),
            new EmailBlock.Paragraph(
                texts["The link works for 24 hours. If you did not create an account, you can ignore this email."]));
    }

    public EmailMessage ResetPassword(string to, string language, string userId, string token)
    {
        using var _ = CurrentLanguage.Use(language);
        return Create(
            to, texts["Reset your password"], AccountFooter,
            new EmailBlock.Paragraph(texts["We received a request to reset the password of your EventTicket account."]),
            Button(texts["Choose a new password"], links.ResetPassword(userId, token)),
            new EmailBlock.Paragraph(
                texts["The link works for 24 hours. If you did not ask for this, you can ignore this email and your password stays the same."]));
    }

    public EmailMessage OrderConfirmation(OrderSummaryViewModel order, EmailAttachment ticketsPdf)
    {
        using var _ = CurrentLanguage.Use(order.Language);
        var rows = EventRows(order.EventTitle, order.StartDate, order.VenueName, order.City);
        rows.Add((texts["Order"], $"#{order.OrderId}"));
        rows.AddRange(order.Tickets
            .Where(t => t.Seat is null)
            .GroupBy(t => (t.TicketTypeName, t.UnitPrice))
            .Select(g => ($"{g.Count()} × {g.Key.TicketTypeName}", g.Sum(t => t.UnitPrice).ToAzn())));
        rows.AddRange(order.Tickets
            .Where(t => t.Seat is not null)
            .Select(t => ($"{texts.Seat(t.Seat!)} ({t.TicketTypeName})", t.UnitPrice.ToAzn())));
        if (order.DiscountCode is not null)
        {
            rows.Add((texts["Discount code {0}", order.DiscountCode], $"-{order.Discount.ToAzn()}"));
        }

        rows.Add((texts["Price paid"], order.TotalPrice.ToAzn()));

        return Create(
            order.CustomerEmail, texts["Your tickets for {0}", order.EventTitle], OrderFooter,
            Greeting(
                order.CustomerName,
                texts["Thank you for your order. Your tickets are attached as a PDF file. Show the QR codes at the entrance, on your phone or printed."]),
            new EmailBlock.Details(rows, HasTotal: true),
            Button(texts["Open My Tickets"], links.MyTickets())) with { Attachments = [ticketsPdf] };
    }

    public EmailMessage OrderRefunded(OrderSummaryViewModel order)
    {
        using var _ = CurrentLanguage.Use(order.Language);
        var rows = EventRows(order.EventTitle, order.StartDate, order.VenueName, order.City);
        rows.Add((texts["Order"], $"#{order.OrderId}"));
        rows.Add((texts["Refunded"], order.TotalPrice.ToAzn()));

        return Create(
            order.CustomerEmail, texts["Your order #{0} was refunded", order.OrderId], OrderFooter,
            Greeting(order.CustomerName, texts["Your order was refunded. Its tickets are no longer valid."]),
            new EmailBlock.Details(rows, HasTotal: true),
            Button(texts["Open My Tickets"], links.MyTickets()));
    }

    /// <summary>One email per buyer, also when they had several orders for the event.</summary>
    public EmailMessage EventCancelled(CancelledEventBuyer buyer, EventSummary ev)
    {
        using var _ = CurrentLanguage.Use(buyer.Language);
        var rows = EventRows(ev.Title, ev.StartDate, ev.VenueName, ev.City);
        rows.Add((
            texts[buyer.OrderIds.Count == 1 ? "Order" : "Orders"],
            string.Join(", ", buyer.OrderIds.Select(id => $"#{id}"))));
        rows.Add((texts["Refunded"], buyer.Refunded.ToAzn()));

        return Create(
            buyer.Email, texts["{0} was cancelled", ev.Title], OrderFooter,
            Greeting(
                buyer.Name,
                texts["Unfortunately, this event was cancelled. Your tickets are no longer valid and what you paid was refunded."]),
            new EmailBlock.Details(rows, HasTotal: true),
            Button(texts["Find another event"], links.Events()));
    }

    public EmailMessage EventApproved(EventSummary ev)
    {
        using var _ = CurrentLanguage.Use(ev.ManagerLanguage);
        return Create(
            ev.ManagerEmail, texts["{0} was approved", ev.Title], ManagerFooter,
            Greeting(ev.ManagerName, texts["Your event was approved and is now public."]),
            new EmailBlock.Details(EventRows(ev.Title, ev.StartDate, ev.VenueName, ev.City)),
            Button(texts["View the event"], links.Event(ev.Id)));
    }

    public EmailMessage EventRejected(EventSummary ev, string reason)
    {
        using var _ = CurrentLanguage.Use(ev.ManagerLanguage);
        return Create(
            ev.ManagerEmail, texts["{0} was rejected", ev.Title], ManagerFooter,
            Greeting(ev.ManagerName, texts["Your event was not approved. The reason is:"]),
            new EmailBlock.Quote(reason),
            new EmailBlock.Details(EventRows(ev.Title, ev.StartDate, ev.VenueName, ev.City)),
            new EmailBlock.Paragraph(texts["You can change the event and save it to send it for approval again."]),
            Button(texts["Edit the event"], links.EditEvent(ev.Id)));
    }

    private EmailMessage Create(string to, string subject, string footer, params EmailBlock[] blocks) =>
        EmailLayout.Create(to, subject, links.Home(), footer, blocks);

    private EmailBlock.Paragraph Greeting(string name, string text) => new($"{texts["Hello {0},", name]}\n\n{text}");

    private EmailBlock.Button Button(string text, string url) => new(text, url, texts["Or open this link:"]);

    private List<(string Label, string Value)> EventRows(string title, DateTime start, string venue, string city) =>
    [
        (texts["Event"], title),
        (texts["When"], start.ToString("d MMM yyyy, HH:mm")),
        (texts["Where"], $"{venue}, {city}")
    ];
}

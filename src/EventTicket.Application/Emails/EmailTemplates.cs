using System.Globalization;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;

namespace EventTicket.Application.Emails;

/// <summary>The texts of all emails. Emails are not tied to a request, so nothing here depends on its language.</summary>
public class EmailTemplates(IAppLinks links)
{
    private const string AccountFooter = "You get this email because someone used this address on EventTicket.";
    private const string OrderFooter = "You get this email because you bought tickets on EventTicket.";
    private const string ManagerFooter = "You get this email because you manage this event on EventTicket.";

    // The address is not confirmed yet and could belong to somebody else, so this email does not repeat
    // the name from the form. Otherwise strangers could use it to send their own text to any address.
    public EmailMessage ConfirmEmail(string to, string userId, string token) => Create(
        to, "Confirm your email address", AccountFooter,
        new EmailBlock.Paragraph("Welcome to EventTicket! Confirm your email address to start buying tickets."),
        new EmailBlock.Button("Confirm email address", links.ConfirmEmail(userId, token)),
        new EmailBlock.Paragraph("The link works for 24 hours. If you did not create an account, you can ignore this email."));

    public EmailMessage ResetPassword(string to, string userId, string token) => Create(
        to, "Reset your password", AccountFooter,
        new EmailBlock.Paragraph("We received a request to reset the password of your EventTicket account."),
        new EmailBlock.Button("Choose a new password", links.ResetPassword(userId, token)),
        new EmailBlock.Paragraph(
            "The link works for 24 hours. If you did not ask for this, you can ignore this email and your password stays the same."));

    public EmailMessage OrderConfirmation(OrderSummaryViewModel order, EmailAttachment ticketsPdf)
    {
        var rows = EventRows(order.EventTitle, order.StartDate, order.VenueName, order.City);
        rows.Add(("Order", $"#{order.OrderId}"));
        rows.AddRange(order.Tickets
            .GroupBy(t => (t.TicketTypeName, t.UnitPrice))
            .Select(g => ($"{g.Count()} × {g.Key.TicketTypeName}", Money(g.Sum(t => t.UnitPrice)))));
        if (order.DiscountCode is not null)
        {
            rows.Add(($"Discount code {order.DiscountCode}", $"-{Money(order.Discount)}"));
        }

        rows.Add(("Price paid", Money(order.TotalPrice)));

        return Create(
            order.CustomerEmail, $"Your tickets for {order.EventTitle}", OrderFooter,
            new EmailBlock.Paragraph(
                $"Hello {order.CustomerName},\n\nthank you for your order. Your tickets are attached as a PDF file. " +
                "Show the QR codes at the entrance, on your phone or printed."),
            new EmailBlock.Details(rows, HasTotal: true),
            new EmailBlock.Button("Open My Tickets", links.MyTickets())) with { Attachments = [ticketsPdf] };
    }

    public EmailMessage OrderRefunded(OrderSummaryViewModel order)
    {
        var rows = EventRows(order.EventTitle, order.StartDate, order.VenueName, order.City);
        rows.Add(("Order", $"#{order.OrderId}"));
        rows.Add(("Refunded", Money(order.TotalPrice)));

        return Create(
            order.CustomerEmail, $"Your order #{order.OrderId} was refunded", OrderFooter,
            new EmailBlock.Paragraph(
                $"Hello {order.CustomerName},\n\nyour order was refunded. Its tickets are no longer valid."),
            new EmailBlock.Details(rows, HasTotal: true),
            new EmailBlock.Button("Open My Tickets", links.MyTickets()));
    }

    /// <summary>One email per buyer, also when they had several orders for the event.</summary>
    public EmailMessage EventCancelled(CancelledEventBuyer buyer, EventSummary ev)
    {
        var rows = EventRows(ev.Title, ev.StartDate, ev.VenueName, ev.City);
        rows.Add((buyer.OrderIds.Count == 1 ? "Order" : "Orders", string.Join(", ", buyer.OrderIds.Select(id => $"#{id}"))));
        rows.Add(("Refunded", Money(buyer.Refunded)));

        return Create(
            buyer.Email, $"{ev.Title} was cancelled", OrderFooter,
            new EmailBlock.Paragraph(
                $"Hello {buyer.Name},\n\nunfortunately, this event was cancelled. " +
                "Your tickets are no longer valid and what you paid was refunded."),
            new EmailBlock.Details(rows, HasTotal: true),
            new EmailBlock.Button("Find another event", links.Events()));
    }

    public EmailMessage EventApproved(EventSummary ev) => Create(
        ev.ManagerEmail, $"{ev.Title} was approved", ManagerFooter,
        new EmailBlock.Paragraph($"Hello {ev.ManagerName},\n\nyour event was approved and is now public."),
        new EmailBlock.Details(EventRows(ev.Title, ev.StartDate, ev.VenueName, ev.City)),
        new EmailBlock.Button("View the event", links.Event(ev.Id)));

    public EmailMessage EventRejected(EventSummary ev, string reason) => Create(
        ev.ManagerEmail, $"{ev.Title} was rejected", ManagerFooter,
        new EmailBlock.Paragraph($"Hello {ev.ManagerName},\n\nyour event was not approved. The reason is:"),
        new EmailBlock.Quote(reason),
        new EmailBlock.Details(EventRows(ev.Title, ev.StartDate, ev.VenueName, ev.City)),
        new EmailBlock.Paragraph("You can change the event and save it to send it for approval again."),
        new EmailBlock.Button("Edit the event", links.EditEvent(ev.Id)));

    private EmailMessage Create(string to, string subject, string footer, params EmailBlock[] blocks) =>
        EmailLayout.Create(to, subject, links.Home(), footer, blocks);

    private static List<(string Label, string Value)> EventRows(string title, DateTime start, string venue, string city) =>
    [
        ("Event", title),
        ("When", start.ToString("d MMM yyyy, HH:mm", CultureInfo.InvariantCulture)),
        ("Where", $"{venue}, {city}")
    ];

    private static string Money(decimal amount) => $"{amount.ToString("N2", CultureInfo.InvariantCulture)} AZN";
}

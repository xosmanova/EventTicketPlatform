using System.Net;
using System.Text;
using EventTicket.Application.Common;
using EventTicket.Application.Emails;
using EventTicket.Application.Interfaces;
using EventTicket.Domain.Constants;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Tests.Setup;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Tests.Services;

/// <summary>Which emails are queued for each action, and what they say.</summary>
public class EmailNotificationTests(TestApp app) : AppTest(app)
{
    [Fact]
    public async Task A_purchase_sends_the_price_paid_the_discount_and_the_tickets_as_a_PDF()
    {
        var user = await CreateUserAsync();
        var ev = await CreateEventAsync();
        await CreateCodeAsync(ev, "MAIL25");

        var order = await BuyAsync(user.Id, ev, quantity: 2, code: "mail25");

        var email = Assert.Single(await EmailsToAsync(user.Email));
        Assert.Equal($"Your tickets for {ev.Title}", email.Subject);
        AssertBoth(
            email, ev.Title, $"#{order.OrderId}", "2 × Standard", "40.00 AZN", "Discount code MAIL25", "-10.00 AZN",
            "Price paid", "30.00 AZN", $"{TestApp.BaseUrl}/Tickets");

        var pdf = Assert.Single(email.Attachments);
        Assert.Equal($"tickets-order-{order.OrderId}.pdf", pdf.FileName);
        AssertPdf(pdf.Content);
    }

    [Fact]
    public async Task A_purchase_without_a_code_does_not_mention_a_discount()
    {
        var user = await CreateUserAsync();

        await BuyAsync(user.Id, await CreateEventAsync());

        var email = Assert.Single(await EmailsToAsync(user.Email));
        Assert.DoesNotContain("iscount", email.Html);
        Assert.DoesNotContain("iscount", email.Text);
    }

    [Fact]
    public async Task A_failed_purchase_sends_nothing()
    {
        var user = await CreateUserAsync();

        Assert.False((await TryBuyAsync(user.Id, await CreateEventAsync(quantity: 1), quantity: 2)).Succeeded);

        Assert.Empty(await EmailsToAsync(user.Email));
    }

    [Fact]
    public async Task Unconfirmed_users_cannot_buy()
    {
        var user = await CreateUserAsync(confirmed: false);
        var ev = await CreateEventAsync();

        var result = await TryBuyAsync(user.Id, ev);

        Assert.False(result.Succeeded);
        Assert.True(result.IsForbidden);
        Assert.Equal(0, await SoldCountAsync(ev));
        Assert.Empty(await EmailsToAsync(user.Email));
    }

    [Fact]
    public async Task A_refund_emails_the_buyer_once()
    {
        var user = await CreateUserAsync();
        var ev = await CreateEventAsync();
        await CreateCodeAsync(ev);
        var order = await BuyAsync(user.Id, ev, quantity: 2, code: "SAVE");

        Assert.True((await RefundAsync()).Succeeded);
        Assert.False((await RefundAsync()).Succeeded);

        var emails = await EmailsToAsync(user.Email);
        Assert.Equal(2, emails.Count); // The confirmation and the refund.
        Assert.Equal($"Your order #{order.OrderId} was refunded", emails[1].Subject);
        AssertBoth(emails[1], ev.Title, "Refunded", "30.00 AZN");
        Assert.Empty(emails[1].Attachments);

        Task<OperationResult> RefundAsync() => Call((IAdminOrderService s) => s.RefundAsync(order.OrderId));
    }

    [Fact]
    public async Task A_cancelled_event_sends_one_email_to_everyone_with_valid_tickets()
    {
        var ev = await CreateEventAsync();
        var twoOrders = await CreateUserAsync();
        var oneOrder = await CreateUserAsync();
        var refundedBefore = await CreateUserAsync();
        var first = await BuyAsync(twoOrders.Id, ev);
        var second = await BuyAsync(twoOrders.Id, ev, quantity: 2);
        await BuyAsync(oneOrder.Id, ev);
        var refunded = await BuyAsync(refundedBefore.Id, ev);
        await Call((IAdminOrderService s) => s.RefundAsync(refunded.OrderId));

        Assert.Equal(3, (await Call((IEventCancellationService s) => s.CancelAsync(ev.Id, ev.ManagerId))).Value);

        var email = Assert.Single(await CancellationsAsync(twoOrders));
        AssertBoth(email, $"#{first.OrderId}, #{second.OrderId}", "60.00 AZN");
        AssertBoth(Assert.Single(await CancellationsAsync(oneOrder)), "20.00 AZN");
        Assert.Empty(await CancellationsAsync(refundedBefore));

        async Task<List<EmailMessage>> CancellationsAsync(AppUser user) =>
            (await EmailsToAsync(user.Email)).Where(e => e.Subject == $"{ev.Title} was cancelled").ToList();
    }

    [Fact]
    public async Task Managers_are_told_when_their_event_is_approved()
    {
        var manager = await CreateUserAsync(RoleNames.Manager);
        var ev = await CreateEventAsync(status: EventStatus.Pending, managerId: manager.Id);

        Assert.True((await Call((IAdminEventService s) => s.ApproveAsync(ev.Id))).Succeeded);
        Assert.False((await Call((IAdminEventService s) => s.ApproveAsync(ev.Id))).Succeeded);

        var email = Assert.Single(await EmailsToAsync(manager.Email));
        Assert.Equal($"{ev.Title} was approved", email.Subject);
        AssertBoth(email, $"{TestApp.BaseUrl}/Events/Details/{ev.Id}");
    }

    [Fact]
    public async Task Managers_are_told_why_their_event_is_rejected()
    {
        const string reason = "<b>Too short</b>\nAdd a description";
        var manager = await CreateUserAsync(RoleNames.Manager);
        var ev = await CreateEventAsync(status: EventStatus.Pending, managerId: manager.Id);

        Assert.True((await Call((IAdminEventService s) => s.RejectAsync(ev.Id, reason))).Succeeded);

        var email = Assert.Single(await EmailsToAsync(manager.Email));
        Assert.Equal($"{ev.Title} was rejected", email.Subject);
        Assert.Contains("&lt;b&gt;Too short&lt;/b&gt;<br>Add a description", email.Html);
        Assert.DoesNotContain("<b>Too", email.Html);
        Assert.Contains("> <b>Too short</b>\n> Add a description", email.Text);
        AssertBoth(email, $"{TestApp.BaseUrl}/Manager/Events/Edit/{ev.Id}");
    }

    [Fact]
    public async Task Unusual_titles_and_names_do_not_break_the_email_or_the_PDF()
    {
        const string title = "Yay Konserti ƏəĞğŞşİı 🎉 <script>\r\nBcc: x@example.com";
        var user = await CreateUserAsync();
        var ev = await CreateEventAsync();
        await Db(db => db.Events.Where(e => e.Id == ev.Id).ExecuteUpdateAsync(s => s.SetProperty(e => e.Title, title)));

        await BuyAsync(user.Id, ev, quantity: 10);

        var email = Assert.Single(await EmailsToAsync(user.Email));
        Assert.DoesNotContain(email.Subject, char.IsControl);
        Assert.DoesNotContain("<script>", email.Html);
        AssertPdf(Assert.Single(email.Attachments).Content);
    }

    /// <summary>The HTML and the plain text must both contain these texts.</summary>
    private static void AssertBoth(EmailMessage email, params string[] texts)
    {
        var html = WebUtility.HtmlDecode(email.Html);
        Assert.All(texts, text =>
        {
            Assert.Contains(text, html);
            Assert.Contains(text, email.Text);
        });
        Assert.Contains("EventTicket", email.Text);
        Assert.DoesNotContain("localhost", email.Text);
    }

    private static void AssertPdf(byte[] content) => Assert.Equal("%PDF-", Encoding.ASCII.GetString(content, 0, 5));
}

using EventTicket.Application.Common;
using EventTicket.Application.Emails;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Entities;
using EventTicket.Infrastructure.Data;
using EventTicket.Infrastructure.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EventTicket.Infrastructure.Email;

/// <summary>
/// Queues the email for something that has just happened. Call it after the transaction is committed.
/// It never throws: a problem with an email is logged and must not make the action itself fail.
/// </summary>
public class EmailNotifications(
    AppDbContext db,
    UserManager<AppUser> userManager,
    ITicketPdfService ticketPdfService,
    EmailTemplates templates,
    IEmailQueue queue,
    ILogger<EmailNotifications> logger)
{
    public Task ConfirmEmailAsync(AppUser user) => TryAsync(async () =>
        queue.Enqueue(templates.ConfirmEmail(
            user.Email!, user.PreferredLanguage, user.Id, await userManager.GenerateEmailConfirmationTokenAsync(user))));

    public Task ResetPasswordAsync(AppUser user) => TryAsync(async () =>
        queue.Enqueue(templates.ResetPassword(
            user.Email!, user.PreferredLanguage, user.Id, await userManager.GeneratePasswordResetTokenAsync(user))));

    public Task OrderPaidAsync(int orderId) => TryAsync(async () =>
    {
        var order = await GetOrderAsync(orderId);
        var pdf = ticketPdfService.Create(order);
        queue.Enqueue(templates.OrderConfirmation(order, new EmailAttachment(pdf.FileName, pdf.ContentType, pdf.Content)));
    });

    public Task OrderRefundedAsync(int orderId) => TryAsync(async () =>
        queue.Enqueue(templates.OrderRefunded(await GetOrderAsync(orderId))));

    public Task EventCancelledAsync(int eventId, IReadOnlyList<CancelledEventBuyer> buyers) => TryAsync(async () =>
    {
        if (buyers.Count == 0)
        {
            return;
        }

        var ev = await GetEventAsync(eventId);
        foreach (var buyer in buyers)
        {
            queue.Enqueue(templates.EventCancelled(buyer, ev));
        }
    });

    public Task EventApprovedAsync(int eventId) => TryAsync(async () =>
        queue.Enqueue(templates.EventApproved(await GetEventAsync(eventId))));

    public Task EventRejectedAsync(int eventId, string reason) => TryAsync(async () =>
        queue.Enqueue(templates.EventRejected(await GetEventAsync(eventId), reason)));

    private async Task TryAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "An email could not be created.");
        }
    }

    private Task<OrderSummaryViewModel> GetOrderAsync(int orderId) =>
        db.Orders.Where(o => o.Id == orderId).ToSummary().SingleAsync();

    private Task<EventSummary> GetEventAsync(int eventId) =>
        db.Events
            .Where(e => e.Id == eventId)
            .Select(e => new EventSummary(
                e.Id, e.Title, e.StartDate.AddHours(BakuTime.UtcOffsetHours), e.Venue.Name, e.Venue.City,
                e.Manager.FullName, e.Manager.Email!, e.Manager.PreferredLanguage))
            .SingleAsync();
}

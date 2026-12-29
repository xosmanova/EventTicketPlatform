using EventTicket.Application.Emails;

namespace EventTicket.Application.Interfaces;

public interface IEmailSender
{
    /// <summary>Sends the email now and throws when that fails. Services use <see cref="IEmailQueue"/> instead.</summary>
    Task SendAsync(EmailMessage email, CancellationToken cancellationToken);
}

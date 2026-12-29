using EventTicket.Application.Emails;

namespace EventTicket.Application.Interfaces;

public interface IEmailQueue
{
    /// <summary>Hands the email to the background service, which sends it and tries again when that fails.
    /// Returns at once.</summary>
    void Enqueue(EmailMessage email);
}

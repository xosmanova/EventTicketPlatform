using System.Threading.Channels;
using EventTicket.Application.Emails;
using EventTicket.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace EventTicket.Infrastructure.Email;

/// <param name="Attempt">1 for the first try.</param>
public record QueuedEmail(EmailMessage Message, int Attempt);

/// <summary>
/// Emails that wait for the background service. They are only in memory, so emails that could not be sent
/// before the application stops are lost.
/// </summary>
public class EmailQueue(ILogger<EmailQueue> logger) : IEmailQueue
{
    // Not bounded: a purchase must neither wait for a full queue nor lose its email.
    private readonly Channel<QueuedEmail> _channel =
        Channel.CreateUnbounded<QueuedEmail>(new UnboundedChannelOptions { SingleReader = true });

    public ChannelReader<QueuedEmail> Reader => _channel.Reader;

    public void Enqueue(EmailMessage email) => Enqueue(new QueuedEmail(email, Attempt: 1));

    public void Enqueue(QueuedEmail email)
    {
        if (!_channel.Writer.TryWrite(email))
        {
            logger.LogError("Email \"{Subject}\" is lost because the application is stopping.", email.Message.Subject);
        }
    }

    /// <summary>Refuses new emails. The reader ends after the ones that are already waiting.</summary>
    public void Complete() => _channel.Writer.TryComplete();
}

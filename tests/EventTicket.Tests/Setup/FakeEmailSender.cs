using System.Collections.Concurrent;
using EventTicket.Application.Emails;
using EventTicket.Application.Interfaces;

namespace EventTicket.Tests.Setup;

/// <summary>Keeps the emails instead of sending them.</summary>
public class FakeEmailSender : IEmailSender
{
    private readonly ConcurrentQueue<EmailMessage> _sent = new();
    private int _failures;

    public IReadOnlyCollection<EmailMessage> Sent => _sent;

    /// <summary>How often <see cref="SendAsync"/> was called, including the failed calls.</summary>
    public int Attempts { get; private set; }

    /// <summary>Makes the next calls fail, as if the SMTP server did not answer.</summary>
    public void FailNext(int times) => _failures = times;

    public Task SendAsync(EmailMessage email, CancellationToken cancellationToken)
    {
        Attempts++;
        if (_failures > 0)
        {
            _failures--;
            throw new IOException("The SMTP server does not answer.");
        }

        _sent.Enqueue(email);
        return Task.CompletedTask;
    }

    public async Task WaitForAsync(EmailMessage email)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (!_sent.Contains(email))
        {
            await Task.Delay(10, timeout.Token);
        }
    }
}

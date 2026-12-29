using EventTicket.Application.Interfaces;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EventTicket.Infrastructure.Email;

/// <summary>Sends the emails of the queue one after the other.</summary>
public class EmailBackgroundService(EmailQueue queue, IEmailSender sender, ILogger<EmailBackgroundService> logger)
    : BackgroundService
{
    /// <summary>How long to wait after each failed attempt. After the last retry the email is given up.</summary>
    public IReadOnlyList<TimeSpan> RetryDelays { get; init; } =
        [TimeSpan.FromSeconds(10), TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5)];

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        // Send what is already waiting. The host cancels the token when stopping takes too long (30 seconds).
        queue.Complete();
        if (ExecuteTask is { } running)
        {
            await Task.WhenAny(running, Task.Delay(Timeout.Infinite, cancellationToken));
        }

        await base.StopAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Return to the host at once, so a slow first email cannot delay the start of the website.
        await Task.Yield();

        await foreach (var email in queue.Reader.ReadAllAsync(stoppingToken))
        {
            await SendAsync(email, stoppingToken);
        }
    }

    // The recipient is not logged, because log files should not contain personal data.
    private async Task SendAsync(QueuedEmail email, CancellationToken stoppingToken)
    {
        try
        {
            await sender.SendAsync(email.Message, stoppingToken);
            logger.LogInformation("Email \"{Subject}\" was sent.", email.Message.Subject);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            logger.LogError("Email \"{Subject}\" is lost because the application is stopping.", email.Message.Subject);
        }
        catch (Exception exception)
        {
            if (email.Attempt > RetryDelays.Count)
            {
                logger.LogError(
                    exception, "Email \"{Subject}\" failed {Attempts} times and is given up.",
                    email.Message.Subject, email.Attempt);
                return;
            }

            var delay = RetryDelays[email.Attempt - 1];
            logger.LogWarning(
                exception, "Email \"{Subject}\" failed on attempt {Attempt}. Next attempt in {Delay}.",
                email.Message.Subject, email.Attempt, delay);

            // Not awaited, so the emails behind this one do not have to wait too.
            _ = RetryLaterAsync(email with { Attempt = email.Attempt + 1 }, delay, stoppingToken);
        }
    }

    private async Task RetryLaterAsync(QueuedEmail email, TimeSpan delay, CancellationToken stoppingToken)
    {
        // When the application stops, the queue refuses the email and logs it as lost.
        await Task.Delay(delay, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        queue.Enqueue(email);
    }
}

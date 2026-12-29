using EventTicket.Application.Emails;
using EventTicket.Infrastructure.Email;
using EventTicket.Tests.Setup;
using Microsoft.Extensions.Logging.Abstractions;

namespace EventTicket.Tests.Services;

public class EmailQueueTests
{
    private readonly FakeEmailSender _sender = new();
    private readonly EmailQueue _queue = new(NullLogger<EmailQueue>.Instance);

    [Fact]
    public async Task A_failed_email_is_sent_again()
    {
        using var service = CreateService(retries: 2);
        _sender.FailNext(2);
        await service.StartAsync(CancellationToken.None);

        var email = Email("a");
        _queue.Enqueue(email);
        await _sender.WaitForAsync(email);

        Assert.Equal(3, _sender.Attempts);
        Assert.Single(_sender.Sent);
        await service.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task An_email_that_keeps_failing_is_given_up_and_the_next_one_is_still_sent()
    {
        using var service = CreateService(retries: 2);
        _sender.FailNext(3);
        await service.StartAsync(CancellationToken.None);

        _queue.Enqueue(Email("bad"));
        await WaitUntilAsync(() => _sender.Attempts == 3);
        var good = Email("good");
        _queue.Enqueue(good);
        await _sender.WaitForAsync(good);

        Assert.Equal(4, _sender.Attempts);
        Assert.Equal([good], _sender.Sent);
        await service.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Other_emails_do_not_wait_for_the_retry_of_a_failed_one()
    {
        using var service = new EmailBackgroundService(_queue, _sender, NullLogger<EmailBackgroundService>.Instance)
        {
            RetryDelays = [TimeSpan.FromHours(1)]
        };
        _sender.FailNext(1);
        await service.StartAsync(CancellationToken.None);

        _queue.Enqueue(Email("bad"));
        var good = Email("good");
        _queue.Enqueue(good);

        await _sender.WaitForAsync(good);

        // Stopping does not wait for the hour either.
        await service.StopAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal([good], _sender.Sent);
    }

    [Fact]
    public async Task Emails_that_are_waiting_are_sent_before_the_application_stops()
    {
        using var service = CreateService(retries: 0);
        var emails = Enumerable.Range(0, 50).Select(i => Email($"{i}")).ToList();
        emails.ForEach(_queue.Enqueue);

        await service.StartAsync(CancellationToken.None);
        await service.StopAsync(CancellationToken.None);

        Assert.Equal(emails, _sender.Sent);
    }

    private EmailBackgroundService CreateService(int retries) =>
        new(_queue, _sender, NullLogger<EmailBackgroundService>.Instance)
        {
            RetryDelays = Enumerable.Repeat(TimeSpan.Zero, retries).ToList()
        };

    private static EmailMessage Email(string subject) => new("to@example.com", subject, "", "");

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (!condition())
        {
            await Task.Delay(10, timeout.Token);
        }
    }
}

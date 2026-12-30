using System.Threading.Channels;
using EventTicket.Application.Dtos;
using EventTicket.Application.Interfaces;
using EventTicket.Tests.Setup;
using EventTicket.Web.Realtime;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace EventTicket.Tests.Services;

public class RealtimeQueueTests
{
    [Fact]
    public async Task A_message_that_fails_affects_neither_the_caller_nor_the_next_message()
    {
        var data = new FakeData();
        await using var services = new ServiceCollection()
            .AddScoped(_ => new RealtimeSender(data, null!, null!, null!, null!, TestTexts.Localizer))
            .BuildServiceProvider();
        var notifier = new RealtimeNotifier();
        using var service = new RealtimeBackgroundService(
            notifier, services.GetRequiredService<IServiceScopeFactory>(), NullLogger<RealtimeBackgroundService>.Instance);
        await service.StartAsync(CancellationToken.None);

        notifier.TicketsChanged(FakeData.FailingEventId);
        notifier.TicketsChanged(2);

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        Assert.Equal(FakeData.FailingEventId, await data.Requested.Reader.ReadAsync(timeout.Token));
        Assert.Equal(2, await data.Requested.Reader.ReadAsync(timeout.Token));

        // Messages after the end of the service are dropped without an error.
        await service.StopAsync(CancellationToken.None);
        notifier.TicketsChanged(3);
    }

    /// <summary>Has no events, so nothing is sent.</summary>
    private class FakeData : IRealtimeDataService
    {
        public const int FailingEventId = 1;

        public Channel<int> Requested { get; } = Channel.CreateUnbounded<int>();

        public Task<EventAvailabilityDto?> GetAvailabilityAsync(int eventId, CancellationToken cancellationToken)
        {
            Requested.Writer.TryWrite(eventId);
            return eventId == FailingEventId
                ? throw new InvalidOperationException("The database does not answer.")
                : Task.FromResult<EventAvailabilityDto?>(null);
        }

        public Task<EventSalesDto?> GetSalesAsync(int eventId, string? managerId, CancellationToken cancellationToken) =>
            Task.FromResult<EventSalesDto?>(null);

        public Task<NotificationEvent?> GetEventAsync(int eventId, CancellationToken cancellationToken) =>
            Task.FromResult<NotificationEvent?>(null);

        public Task<IReadOnlyList<NotificationRecipient>> GetAdminsAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<NotificationRecipient>>([]);
    }
}

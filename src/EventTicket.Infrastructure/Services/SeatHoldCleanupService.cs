using EventTicket.Application.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EventTicket.Infrastructure.Services;

/// <summary>Deletes expired seat holds every minute. Nothing depends on it: every query ignores expired holds.</summary>
public class SeatHoldCleanupService(
    IServiceScopeFactory scopes, TimeProvider timeProvider, ILogger<SeatHoldCleanupService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, timeProvider);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var removed = await scope.ServiceProvider.GetRequiredService<ISeatService>().RemoveExpiredAsync(stoppingToken);
                if (removed > 0)
                {
                    logger.LogInformation("{Count} expired seat holds were deleted.", removed);
                }
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                // For example when the database is away for a moment. The next run tries again.
                logger.LogError(exception, "Expired seat holds could not be deleted.");
            }
        }
    }
}

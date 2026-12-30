namespace EventTicket.Web.Realtime;

/// <summary>Sends the waiting messages. A message that fails is logged and skipped; the pages get the next one.</summary>
public class RealtimeBackgroundService(
    RealtimeNotifier notifier, IServiceScopeFactory scopes, ILogger<RealtimeBackgroundService> logger)
    : BackgroundService
{
    /// <summary>A browser that does not accept its messages must not hold up all others.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var send in notifier.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                timeout.CancelAfter(Timeout);
                await using var scope = scopes.CreateAsyncScope();
                await send(scope.ServiceProvider.GetRequiredService<RealtimeSender>(), timeout.Token);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(exception, "A live update could not be sent.");
            }
        }
    }
}

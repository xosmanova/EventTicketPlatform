using EventTicket.Application.Interfaces;

namespace EventTicket.Web.Realtime;

public static class RealtimeExtensions
{
    public static IServiceCollection AddRealtime(this IServiceCollection services)
    {
        services.AddSignalR();
        services.AddSingleton<RealtimeNotifier>();
        services.AddSingleton<IRealtimeNotifier>(provider => provider.GetRequiredService<RealtimeNotifier>());
        services.AddScoped<RealtimeSender>();
        services.AddHostedService<RealtimeBackgroundService>();
        return services;
    }

    public static void MapRealtime(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapHub<EventHub>(EventHub.Url);
        endpoints.MapHub<NotificationHub>(NotificationHub.Url);
    }
}

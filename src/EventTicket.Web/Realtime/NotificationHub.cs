using EventTicket.Application.Dtos;
using EventTicket.Application.Interfaces;
using EventTicket.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace EventTicket.Web.Realtime;

public interface INotificationClient
{
    Task Notify(NotificationDto notification, CancellationToken cancellationToken);

    /// <summary>How many events wait for approval. Only sent to admins.</summary>
    Task PendingCountChanged(int count, CancellationToken cancellationToken);
}

/// <summary>Messages for single users. The server chooses who gets them, so there is nothing to join.</summary>
[Authorize(Roles = Roles)]
public class NotificationHub(IAdminEventService eventService) : Hub<INotificationClient>
{
    public const string Url = "/hubs/notifications";

    /// <summary>The roles that get notifications.</summary>
    public const string Roles = $"{RoleNames.Admin},{RoleNames.Manager}";

    [Authorize(Roles = RoleNames.Admin)]
    public Task<int> GetPendingCount() => eventService.GetPendingCountAsync(Context.ConnectionAborted);
}

using Microsoft.AspNetCore.SignalR;
using ReviewNotificationModule.Application.Ports;

namespace ReviewNotificationModule.Presentation.Hubs;

internal sealed class SignalRNotificationRealtime : INotificationRealtime
{
    private readonly IHubContext<NotificationHub> _hub;

    public SignalRNotificationRealtime(IHubContext<NotificationHub> hub)
    {
        _hub = hub;
    }

    public Task NotifyChangedAsync(Guid userId, CancellationToken cancellationToken)
    {
        return _hub.Clients.Group(NotificationHub.UserGroup(userId))
            .SendCoreAsync(NotificationHub.RefreshEvent, Array.Empty<object>(), cancellationToken);
    }
}

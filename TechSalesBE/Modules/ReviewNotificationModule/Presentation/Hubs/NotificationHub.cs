using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace ReviewNotificationModule.Presentation.Hubs;

[Authorize]
public sealed class NotificationHub : Hub
{
    public const string Route = "/hubs/notifications";
    public const string RefreshEvent = "NotificationsChanged";

    public static string UserGroup(Guid userId) => $"notifications:{userId:D}";

    public override async Task OnConnectedAsync()
    {
        string? subject = Context.User?.FindFirst("sub")?.Value;
        if (!Guid.TryParse(subject, out Guid userId) || userId == Guid.Empty)
        {
            Context.Abort();
            return;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, UserGroup(userId), Context.ConnectionAborted);
        await base.OnConnectedAsync();
    }
}

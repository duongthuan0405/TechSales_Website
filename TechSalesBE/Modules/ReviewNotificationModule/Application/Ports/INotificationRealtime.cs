namespace ReviewNotificationModule.Application.Ports;

internal interface INotificationRealtime
{
    Task NotifyChangedAsync(Guid userId, CancellationToken cancellationToken);
}

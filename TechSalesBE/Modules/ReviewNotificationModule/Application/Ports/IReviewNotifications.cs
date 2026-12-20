namespace ReviewNotificationModule.Application.Ports;

public interface IReviewNotifications
{
    Task PublishAsync(string action, Guid reviewId, Guid? actorId, CancellationToken cancellationToken);
}

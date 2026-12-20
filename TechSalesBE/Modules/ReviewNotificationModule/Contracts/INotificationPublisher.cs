namespace ReviewNotificationModule.Contracts;

public interface INotificationPublisher
{
    Task PublishAsync(Guid userId, string kind, Guid? referenceId, string title, string content,
        CancellationToken cancellationToken = default);
}

namespace OrderingModule.Application.Ports;

public interface IOrderNotifications
{
    Task PublishAsync(string action, Guid orderId, Guid? actorId, CancellationToken cancellationToken);
}

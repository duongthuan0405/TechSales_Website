namespace AfterSaleModule.Application.Ports;

public interface IAfterSaleNotifications
{
    Task PublishAsync(string action, Guid ticketId, Guid? actorId, CancellationToken cancellationToken);
}

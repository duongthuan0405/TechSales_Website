namespace PaymentRefundModule.Application.Ports;

public interface IPaymentNotifications
{
    Task PublishAsync(string action, Guid referenceId, Guid? actorId, CancellationToken cancellationToken);
}

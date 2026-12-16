namespace OrderingModule.Application.Ports;

public interface IOrderingCancellationPayments
{
    Task ReconcileAsync(Guid orderId, CancellationToken cancellationToken);
}

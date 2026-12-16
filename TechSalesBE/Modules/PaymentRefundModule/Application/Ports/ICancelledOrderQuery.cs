namespace PaymentRefundModule.Application.Ports;

public interface ICancelledOrderQuery
{
    Task<bool> IsCancelledAsync(Guid orderId, CancellationToken cancellationToken = default);
}

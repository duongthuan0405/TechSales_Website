namespace PaymentRefundModule.Contracts;

public interface IOrderCancellationPayments
{
    Task ReconcileAsync(Guid orderId, CancellationToken cancellationToken = default);
}

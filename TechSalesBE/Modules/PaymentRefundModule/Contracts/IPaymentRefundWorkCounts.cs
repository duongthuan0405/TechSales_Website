namespace PaymentRefundModule.Contracts;

public interface IPaymentRefundWorkCounts
{
    Task<PaymentRefundWorkCounts> GetAsync(CancellationToken cancellationToken = default);
}

public sealed record PaymentRefundWorkCounts(int PendingPayments, int PendingRefunds);

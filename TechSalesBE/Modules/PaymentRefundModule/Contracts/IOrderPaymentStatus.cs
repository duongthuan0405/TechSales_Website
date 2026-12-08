namespace PaymentRefundModule.Contracts;

public interface IOrderPaymentStatus
{
    Task<OrderPaymentStatusSnapshot?> GetAsync(Guid orderId, CancellationToken cancellationToken = default);
}

public sealed record OrderPaymentStatusSnapshot(string Status, string? MethodType, string? MethodCode);

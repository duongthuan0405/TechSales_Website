namespace OrderingModule.Application.Ports;

public interface IOrderingPayments
{
    Task<OrderingPaymentSnapshot?> GetLatestOrderPaymentAsync(
        Guid orderId,
        CancellationToken cancellationToken);
}

public sealed record OrderingPaymentSnapshot(string? PaymentMethod, string? PaymentStatus);

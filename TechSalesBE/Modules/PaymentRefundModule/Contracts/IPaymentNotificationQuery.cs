namespace PaymentRefundModule.Contracts;

public interface IPaymentNotificationQuery
{
    Task<PaymentNotificationReference?> GetPaymentAsync(Guid paymentId, CancellationToken cancellationToken = default);
    Task<RefundNotificationReference?> GetRefundAsync(Guid refundId, CancellationToken cancellationToken = default);
}

public sealed record PaymentNotificationReference(Guid ReferenceId, string Type);
public sealed record RefundNotificationReference(Guid OrderId, Guid? ReturnTicketId);

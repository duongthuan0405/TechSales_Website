using PaymentRefundModule.Domain.Enums;

namespace PaymentRefundModule.Application.Ports;

public interface IPaymentReferenceQuery
{
    Task<PaymentReferenceSnapshot?> GetAsync(PaymentType type, Guid refId, Guid customerId,
        CancellationToken cancellationToken = default);
}

public sealed record PaymentReferenceSnapshot(bool IsOwned, bool IsCancelled, long? Amount);

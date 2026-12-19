using PaymentRefundModule.Domain.Enums;

namespace PaymentRefundModule.Application.Ports;

public interface IManagedPaymentReferenceSource
{
    Task<ManagedPaymentReferenceSource?> GetAsync(PaymentType type, Guid refId, CancellationToken cancellationToken = default);
}

public sealed record ManagedPaymentReferenceSource(Guid RefId, Guid CustomerId, long? Amount, bool IsCancelled);

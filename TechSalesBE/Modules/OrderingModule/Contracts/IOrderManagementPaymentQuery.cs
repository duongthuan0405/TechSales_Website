namespace OrderingModule.Contracts;

// Trusted management lookup; HTTP callers must be authorized as order managers by their endpoint.
public interface IOrderManagementPaymentQuery
{
    Task<ManagedOrderPaymentSnapshot?> GetAsync(Guid orderId, CancellationToken cancellationToken = default);
}

public sealed record ManagedOrderPaymentSnapshot(Guid OrderId, Guid CustomerId, long Amount, bool IsCancelled);

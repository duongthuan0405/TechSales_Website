namespace AfterSaleModule.Contracts;

public interface IRepairPaymentQuery
{
    Task<RepairPaymentSnapshot?> GetAsync(Guid repairId, CancellationToken cancellationToken = default);
}

public sealed record RepairPaymentSnapshot(Guid CustomerId, long? Amount);

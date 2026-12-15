namespace AfterSaleModule.Contracts;

public interface IRepairPaymentQuery
{
    // repairId is the RepairTicket ID. Amount is null until every item has a finalized fee.
    Task<RepairPaymentSnapshot?> GetAsync(Guid repairId, CancellationToken cancellationToken = default);
}

public sealed record RepairPaymentSnapshot(Guid CustomerId, long? Amount);

namespace AfterSaleModule.Contracts;

public interface IAfterSaleReportingQuery
{
    Task<List<RepairReportingTicket>> GetRepairCandidatesAsync(DateTimeOffset fromInclusive,
        DateTimeOffset toExclusive, List<Guid> paidRepairIds, CancellationToken cancellationToken);

    Task<List<ReturnReportingLink>> GetReturnLinksAsync(List<Guid> returnTicketIds,
        CancellationToken cancellationToken);
}

public sealed record RepairReportingTicket(Guid Id, List<RepairReportingItem> Items);

public sealed record RepairReportingItem(bool IsCompletedOrCancelled, long? FinalAmount,
    DateTimeOffset? DeliveredToCustomerAt);

public sealed record ReturnReportingLink(Guid ReturnTicketId, Guid OrderId);

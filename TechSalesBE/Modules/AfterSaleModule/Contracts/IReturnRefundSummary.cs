namespace AfterSaleModule.Contracts;
public interface IReturnRefundSummary
{
    Task<ReturnRefundSummary?> GetAsync(Guid ticketId, CancellationToken cancellationToken = default);
}
public sealed record ReturnRefundSummary(Guid TicketId, Guid OrderId, Guid CustomerId,
    string ContactName, string ContactPhone, string? ContactNote, string Status,
    long? ApprovedRefundAmount, bool ReadyForRefund, List<ReturnRefundItemSummary> Items, List<ReturnRefundRemainingStep> RemainingSteps);
public sealed record ReturnRefundItemSummary(Guid ItemId, Guid ProductId, string SerialNumber, string Decision,
    long? RefundAmount, DateTimeOffset? InventoryProcessedAt, DateTimeOffset? ReturnedToCustomerAt);
public sealed record ReturnRefundRemainingStep(string Code, Guid? ItemId, string Description);

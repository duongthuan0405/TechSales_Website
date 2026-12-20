namespace AfterSaleModule.Application.UseCases.GetReturnTicketById;

public sealed record GetReturnTicketById_UCOutput(Guid Id, Guid OrderId, Guid CustomerId,
    string ContactName, string ContactPhone, string? ContactNote, Guid CreatedBy,
    string ReasonDescription, string Status, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt,
    Guid? ReviewedBy, DateTimeOffset? ReviewedAt, DateTimeOffset? CompletedAt,
    long? ApprovedRefundAmount, bool ReadyForRefund, List<ReturnTicketDetailItem> Items,
    string? CancellationReason = null, Guid? CancelledBy = null, DateTimeOffset? CancelledAt = null,
    Guid? CompletedBy = null);

public sealed record ReturnTicketDetailItem(Guid Id, Guid ProductId, string SerialNumber,
    string Decision, string? CheckingDescription, long? RefundAmount, string? StockDisposition,
    DateTimeOffset? InventoryProcessedAt, DateTimeOffset? ReturnedToCustomerAt,
    Guid? InventoryProcessedBy = null, Guid? ReturnedToCustomerBy = null);

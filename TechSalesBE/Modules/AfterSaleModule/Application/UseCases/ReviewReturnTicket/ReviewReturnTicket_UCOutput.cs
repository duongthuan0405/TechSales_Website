namespace AfterSaleModule.Application.UseCases.ReviewReturnTicket;

public sealed record ReviewReturnTicket_UCOutput(Guid Id, string Status, Guid? ReviewedBy, DateTimeOffset? ReviewedAt,
    DateTimeOffset UpdatedAt, long? ApprovedRefundAmount, List<ReviewedReturnItem> Items);

public sealed record ReviewedReturnItem(Guid Id, Guid ProductId, string SerialNumber, string Decision,
    string? CheckingDescription, string? StockDisposition, long? RefundAmount);

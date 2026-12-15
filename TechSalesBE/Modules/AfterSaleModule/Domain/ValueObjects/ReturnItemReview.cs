using AfterSaleModule.Domain.Enums;

namespace AfterSaleModule.Domain.ValueObjects;

// RefundAmount is calculated from the original order by the backend, not bound from an HTTP request.
internal sealed record ReturnItemReview(Guid ItemId, ReturnItemDecision Decision,
    string? CheckingDescription, ReturnStockDisposition? StockDisposition, long RefundAmount);

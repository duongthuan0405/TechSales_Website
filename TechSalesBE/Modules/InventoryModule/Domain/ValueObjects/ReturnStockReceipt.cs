namespace InventoryModule.Domain.ValueObjects;
internal sealed record ReturnStockReceipt(Guid OperationId, Guid ProductId, string SerialNumber, string TargetStatus, DateTimeOffset ProcessedAt);

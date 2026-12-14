namespace InventoryModule.Contracts;
public interface IReturnInventory
{
    Task<ReturnInventoryReceipt> ReceiveAsync(Guid operationId, Guid productId, string serialNumber, string targetStatus, CancellationToken cancellationToken = default);
}
public sealed record ReturnInventoryReceipt(Guid OperationId, Guid ProductId, string SerialNumber, string TargetStatus, DateTimeOffset ProcessedAt);

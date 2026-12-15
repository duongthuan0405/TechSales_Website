namespace InventoryModule.Contracts;

public interface IOrderInventory
{
    // Reserve quantities only; Allocate validates explicitly supplied serials at approval and is repeatable for the same order.
    Task ReserveAsync(Guid orderId, List<OrderStockItem> items, CancellationToken cancellationToken = default);
    Task AllocateAsync(Guid orderId, List<OrderStockUnit> units, CancellationToken cancellationToken = default);
    Task ReleaseAsync(Guid orderId, CancellationToken cancellationToken = default);
    Task SellAsync(Guid orderId, List<OrderStockUnit> units, CancellationToken cancellationToken = default);
}

public sealed record OrderStockItem(Guid ProductId, int Quantity);
public sealed record OrderStockUnit(Guid ProductId, string SerialNumber);

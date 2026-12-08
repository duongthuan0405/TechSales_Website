namespace OrderingModule.Application.Ports;

public interface IOrderingInventory
{
    Task ReserveAsync(
        Guid orderId,
        List<OrderingInventoryItem> items,
        CancellationToken cancellationToken);

    Task AssignUnitsAsync(
        Guid orderId,
        List<OrderingProductSerial> units,
        CancellationToken cancellationToken);

    Task ReleaseAsync(
        Guid orderId,
        CancellationToken cancellationToken);

    Task MarkUnitsSoldAsync(
        Guid orderId,
        List<OrderingProductSerial> units,
        CancellationToken cancellationToken);
}

public sealed record OrderingInventoryItem(Guid ProductId, int Quantity);

public sealed record OrderingProductSerial(Guid ProductId, string SerialNumber);

namespace OrderingModule.Application.Ports;

public interface IOrderingInventory
{
    Task ReserveAsync(
        Guid orderId,
        List<OrderingInventoryItem> items,
        CancellationToken cancellationToken);

    Task<List<OrderingProductSerial>> GetReservedUnitsAsync(
        Guid orderId,
        CancellationToken cancellationToken);

    Task ReleaseAsync(
        Guid orderId,
        CancellationToken cancellationToken);

    Task MarkUnitsSoldAsync(
        List<OrderingProductSerial> units,
        CancellationToken cancellationToken);
}

public sealed record OrderingInventoryItem(Guid ProductId, int Quantity);

public sealed record OrderingProductSerial(Guid ProductId, string SerialNumber);

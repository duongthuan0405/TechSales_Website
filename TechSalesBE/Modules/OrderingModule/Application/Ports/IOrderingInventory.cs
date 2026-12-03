namespace OrderingModule.Application.Ports;

public interface IOrderingInventory
{
    Task MarkUnitsSoldAsync(
        List<OrderingProductSerial> units,
        CancellationToken cancellationToken);
}

public sealed record OrderingProductSerial(Guid ProductId, string SerialNumber);

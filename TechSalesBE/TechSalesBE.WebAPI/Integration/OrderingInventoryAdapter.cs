using OrderingModule.Application.Ports;

namespace TechSalesBE.WebAPI.Integration;

internal sealed class OrderingInventoryAdapter : IOrderingInventory
{
    private readonly ILogger<OrderingInventoryAdapter> _logger;

    public OrderingInventoryAdapter(ILogger<OrderingInventoryAdapter> logger)
    {
        _logger = logger;
    }

    public Task MarkUnitsSoldAsync(
        List<OrderingProductSerial> units,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (units.Count == 0)
        {
            return Task.CompletedTask;
        }

        _logger.LogWarning(
            "Mock Ordering Inventory adapter received {UnitCount} units. No Inventory data was updated.",
            units.Count);

        return Task.CompletedTask;
    }
}

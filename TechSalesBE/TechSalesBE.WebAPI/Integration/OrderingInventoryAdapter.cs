using OrderingModule.Application.Ports;
using InventoryModule.Contracts;
namespace TechSalesBE.WebAPI.Integration;
internal sealed class OrderingInventoryAdapter : IOrderingInventory
{
    private readonly IOrderInventory _inventory;
    public OrderingInventoryAdapter(IOrderInventory inventory)
    {
        _inventory = inventory;
    }
    public Task ReserveAsync(Guid orderId, List<OrderingInventoryItem> items, CancellationToken cancellationToken)
    {
        return _inventory.ReserveAsync(orderId, items.Select(item => new OrderStockItem(item.ProductId, item.Quantity)).ToList(), cancellationToken);
    }
    public Task AssignUnitsAsync(Guid orderId, List<OrderingProductSerial> units, CancellationToken cancellationToken)
    {
        return _inventory.AllocateAsync(orderId, units.Select(unit => new OrderStockUnit(unit.ProductId, unit.SerialNumber)).ToList(), cancellationToken);
    }
    public Task ReleaseAsync(Guid orderId, CancellationToken cancellationToken)
    {
        return _inventory.ReleaseAsync(orderId, cancellationToken);
    }
    public Task MarkUnitsSoldAsync(Guid orderId, List<OrderingProductSerial> units, CancellationToken cancellationToken)
    {
        return _inventory.SellAsync(orderId, units.Select(unit => new OrderStockUnit(unit.ProductId, unit.SerialNumber)).ToList(), cancellationToken);
    }
}

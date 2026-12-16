using AfterSaleModule.Application.Ports;
using AfterSaleModule.Domain.ValueObjects;
using InventoryModule.Contracts;

namespace TechSalesBE.WebAPI.Integration;

internal sealed class AfterSaleInventoryAdapter : IAfterSaleInventory
{
    private readonly ISerialUnitQuery _inventory;

    public AfterSaleInventoryAdapter(ISerialUnitQuery inventory)
    {
        _inventory = inventory;
    }

    public async Task<List<AfterSaleUnit>> GetSerialUnitsAsync(string serialNumber, Guid? productId, CancellationToken cancellationToken)
    {
        List<SerialUnitSnapshot> units = await _inventory.GetAsync(serialNumber, productId, cancellationToken);
        return units.Select(item => new AfterSaleUnit(item.ProductId, item.SerialNumber, item.Status)).ToList();
    }
}

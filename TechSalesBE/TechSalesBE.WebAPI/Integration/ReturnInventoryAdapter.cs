using AfterSaleModule.Application.Ports;
namespace TechSalesBE.WebAPI.Integration;
internal sealed class ReturnInventoryAdapter : IReturnInventory
{
    private readonly InventoryModule.Contracts.IReturnInventory _inventory;
    public ReturnInventoryAdapter(InventoryModule.Contracts.IReturnInventory inventory) { _inventory = inventory; }
    public async Task<DateTimeOffset> ReceiveAsync(Guid operationId, Guid productId, string serial, string target, CancellationToken cancellationToken)
    {
        return (await _inventory.ReceiveAsync(operationId, productId, serial, target, cancellationToken)).ProcessedAt;
    }
}

using InventoryModule.Contracts;
using OrderingModule.Application.Ports;

namespace TechSalesBE.WebAPI.Integration;

internal sealed class OrderSerialSuggestionsAdapter : IOrderSerialSuggestions
{
    private readonly IAvailableProductUnits _inventory;

    public OrderSerialSuggestionsAdapter(IAvailableProductUnits inventory)
    {
        _inventory = inventory;
    }

    public async Task<List<OrderingProductSerial>> SuggestAsync(List<OrderingInventoryItem> items, CancellationToken cancellationToken)
    {
        List<OrderStockItem> request = items.Select(item => new OrderStockItem(item.ProductId, item.Quantity)).ToList();
        var units = await _inventory.SuggestAsync(request, cancellationToken);
        return units.Select(unit => new OrderingProductSerial(unit.ProductId, unit.SerialNumber)).ToList();
    }
}

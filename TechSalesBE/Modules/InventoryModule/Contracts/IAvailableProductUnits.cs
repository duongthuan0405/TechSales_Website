namespace InventoryModule.Contracts;

public interface IAvailableProductUnits
{
    // Read-only candidates; does not allocate or reserve. Throws if any product has too few units.
    Task<List<OrderStockUnit>> SuggestAsync(List<OrderStockItem> items, CancellationToken cancellationToken = default);
}

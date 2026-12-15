using InventoryModule.Contracts;
using InventoryModule.Domain.Enums;
using InventoryModule.Domain.Rules;
using InventoryModule.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InventoryModule.Infrastructure.Services;

internal sealed class AvailableProductUnits : IAvailableProductUnits
{
    private readonly InventoryDbContext _db;

    public AvailableProductUnits(InventoryDbContext db)
    {
        _db = db;
    }

    public async Task<List<OrderStockUnit>> SuggestAsync(List<OrderStockItem> items, CancellationToken cancellationToken = default)
    {
        List<OrderStockUnit> result = new List<OrderStockUnit>();
        foreach (OrderStockItem item in items.OrderBy(item => item.ProductId))
        {
            InventoryRules.EnsureProductId(item.ProductId);
            InventoryRules.EnsurePositiveQuantity(item.Quantity);
            List<OrderStockUnit> units = await _db.ProductUnits.AsNoTracking()
                .Where(unit => unit.ProductId == item.ProductId && unit.Status == ProductUnitStatus.IN_STOCK)
                .OrderBy(unit => unit.SerialNumber).Take(item.Quantity)
                .Select(unit => new OrderStockUnit(unit.ProductId, unit.SerialNumber)).ToListAsync(cancellationToken);
            ReservationRules.EnsureSufficientSuggestions(units.Count, item.Quantity);
            result.AddRange(units);
        }
        return result;
    }
}

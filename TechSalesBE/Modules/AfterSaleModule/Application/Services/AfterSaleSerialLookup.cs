using AfterSaleModule.Application.Ports;
using AfterSaleModule.Application.Repositories;
using AfterSaleModule.Domain.Rules;
using AfterSaleModule.Domain.ValueObjects;

namespace AfterSaleModule.Application.Services;

// Shared within AfterSale: intake UCs must call this again under their write locks.
internal sealed class AfterSaleSerialLookup
{
    private readonly IAfterSaleOrders _orders;
    private readonly IAfterSaleInventory _inventory;
    private readonly IAfterSaleSerialHistoryRepository _history;

    public AfterSaleSerialLookup(IAfterSaleOrders orders, IAfterSaleInventory inventory, IAfterSaleSerialHistoryRepository history)
    {
        _orders = orders;
        _inventory = inventory;
        _history = history;
    }

    public async Task<List<AfterSaleSerialAssessment>> GetAsync(string serialNumber, Guid? productId, CancellationToken cancellationToken)
    {
        ReturnTicketRules.EnsureSerial(serialNumber);
        string serial = serialNumber.Trim();
        List<AfterSaleSale> sales = await _orders.GetSerialSalesAsync(serial, productId, cancellationToken);
        List<AfterSaleUnit> units = await _inventory.GetSerialUnitsAsync(serial, productId, cancellationToken);
        List<Guid> productIds = sales.Select(item => item.ProductId).Concat(units.Select(item => item.ProductId))
            .Distinct().OrderBy(id => id).ToList();
        List<AfterSaleCustody> history = await _history.GetAsync(serial, productIds, cancellationToken);
        return productIds.Select(id => AfterSaleSerialRules.Assess(id, serial, sales, units, history)).ToList();
    }
}

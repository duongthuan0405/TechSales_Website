using System.Text.Json;
using InventoryModule.Application.Services;
using InventoryModule.Application.UseCases.ProcessOrderInventory;
using InventoryModule.Contracts;
using InventoryModule.Domain.Entities;
using InventoryModule.Domain.Enums;
using InventoryModule.Domain.Rules;
using InventoryModule.Infrastructure.Persistence;
using InventoryModule.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;

namespace InventoryModule.Infrastructure.Services;

internal sealed class OrderInventoryStore : IOrderInventoryStore
{
    private readonly InventoryDbContext _db;
    private readonly IExecuteAtomically _transaction;

    public OrderInventoryStore(InventoryDbContext db, IExecuteAtomically transaction)
    {
        _db = db;
        _transaction = transaction;
    }

    public Task<ProcessOrderInventory_UCOutput> ExecuteAsync(ProcessOrderInventory_UCInput input, CancellationToken cancellationToken)
    {
        return _transaction.ExecuteAsync(async () =>
        {
            // Serialize retries for an order, including the initial insert (which has no row to lock).
            await _db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({input.OrderId.ToString()}, 731))", cancellationToken);
            List<OrderReservationDbModel> rows = await _db.Set<OrderReservationDbModel>()
                .Where(row => row.OrderId == input.OrderId).OrderBy(row => row.ProductId).ToListAsync(cancellationToken);

            if (input.Operation == InventoryOperation.Reserve)
            {
                List<OrderStockItem> normalized = input.Items.GroupBy(item => item.ProductId)
                    .Select(group => new OrderStockItem(group.Key, checked(group.Sum(item => item.Quantity))))
                    .OrderBy(item => item.ProductId).ToList();
                if (rows.Count > 0)
                {
                    ReservationRules.Ensure(rows.Count == normalized.Count && rows.All(row => row.State != "RELEASED")
                        && normalized.All(item => rows.Any(row => row.ProductId == item.ProductId && row.Quantity == item.Quantity)));
                    return new ProcessOrderInventory_UCOutput(new List<OrderStockUnit>());
                }

                foreach (OrderStockItem item in normalized)
                {
                    InvetoryDbModel stock = await LockStockAsync(item.ProductId, cancellationToken);
                    Inventory domain = new Inventory(stock.ProductId, stock.Quantity, stock.ReservedQuantity);
                    domain.Reserve(item.Quantity);
                    stock.Quantity = domain.Quantity;
                    stock.ReservedQuantity = domain.ReservedQuantity;
                    _db.Add(new OrderReservationDbModel { OrderId = input.OrderId, ProductId = item.ProductId, Quantity = item.Quantity });
                }

                return new ProcessOrderInventory_UCOutput(new List<OrderStockUnit>());
            }

            if (input.Operation == InventoryOperation.Release && rows.Count == 0)
            {
                // No reservation was committed: compensation is a no-op.
                return new ProcessOrderInventory_UCOutput(new List<OrderStockUnit>());
            }

            ReservationRules.Ensure(rows.Count > 0);
            if (input.Operation == InventoryOperation.Allocate)
            {
                ReservationRules.Ensure(input.Units.Count == rows.Sum(row => row.Quantity)
                    && input.Units.All(unit => rows.Any(row => row.ProductId == unit.ProductId)));
            }
            List<OrderStockUnit> result = new List<OrderStockUnit>();
            foreach (OrderReservationDbModel row in rows)
            {
                InvetoryDbModel stock = await LockStockAsync(row.ProductId, cancellationToken);
                List<string> serials = JsonSerializer.Deserialize<List<string>>(row.SerialsJson)!;
                if (input.Operation == InventoryOperation.Allocate)
                {
                    ReservationRules.Ensure(row.State == "RESERVED");
                    List<string> requested = input.Units.Where(unit => unit.ProductId == row.ProductId)
                        .Select(unit => unit.SerialNumber.Trim()).ToList();
                    ReservationRules.Ensure(requested.Count == row.Quantity && ProductUnitRules.HasDistinctSerialNumbers(requested));
                    foreach (string serial in requested)
                    {
                        ProductUnitRules.EnsureSerialNumber(serial);
                    }
                    if (serials.Count == 0)
                    {
                        // The caller supplies the exact serials. Never substitute another unit.
                        List<ProductUnitDbModel> available = await LoadUnitsAsync(row.ProductId, requested, cancellationToken);
                        ReservationRules.Ensure(available.All(unit => unit.Status == ProductUnitStatus.IN_STOCK));
                        foreach (ProductUnitDbModel unit in available)
                        {
                            unit.Status = ProductUnitStatus.RESERVED;
                            serials.Add(unit.SerialNumber);
                        }
                        row.SerialsJson = JsonSerializer.Serialize(serials);
                    }
                    else
                    {
                        ReservationRules.Ensure(requested.ToHashSet(StringComparer.Ordinal).SetEquals(serials));
                        List<ProductUnitDbModel> assigned = await LoadUnitsAsync(row.ProductId, serials, cancellationToken);
                        ReservationRules.Ensure(assigned.All(unit => unit.Status == ProductUnitStatus.RESERVED));
                    }
                    result.AddRange(serials.Select(serial => new OrderStockUnit(row.ProductId, serial)));
                }
                else if (input.Operation == InventoryOperation.Release)
                {
                    if (row.State == "RELEASED")
                    {
                        continue;
                    }
                    ReservationRules.Ensure(row.State == "RESERVED");
                    List<ProductUnitDbModel> units = await LoadUnitsAsync(row.ProductId, serials, cancellationToken);
                    ReservationRules.Ensure(units.All(unit => unit.Status == ProductUnitStatus.RESERVED));
                    foreach (ProductUnitDbModel unit in units)
                    {
                        unit.Status = ProductUnitStatus.IN_STOCK;
                    }
                    Inventory domain = new Inventory(stock.ProductId, stock.Quantity, stock.ReservedQuantity);
                    domain.ReleaseReservation(row.Quantity);
                    stock.Quantity = domain.Quantity;
                    stock.ReservedQuantity = domain.ReservedQuantity;
                    row.State = "RELEASED";
                }
                else if (input.Operation == InventoryOperation.Sell)
                {
                    List<string> requested = input.Units.Where(unit => unit.ProductId == row.ProductId).Select(unit => unit.SerialNumber).ToList();
                    ReservationRules.Ensure(serials.Count == row.Quantity && requested.Count == serials.Count
                        && requested.Distinct(StringComparer.Ordinal).Count() == requested.Count
                        && requested.ToHashSet(StringComparer.Ordinal).SetEquals(serials));
                    ReservationRules.Ensure(row.State == "RESERVED" || row.State == "SOLD");
                    List<ProductUnitDbModel> units = await LoadUnitsAsync(row.ProductId, serials, cancellationToken);
                    if (row.State == "SOLD")
                    {
                        ReservationRules.Ensure(units.All(unit => unit.Status == ProductUnitStatus.SOLD));
                        continue;
                    }
                    ReservationRules.Ensure(units.All(unit => unit.Status == ProductUnitStatus.RESERVED));
                    foreach (ProductUnitDbModel unit in units)
                    {
                        unit.Status = ProductUnitStatus.SOLD;
                    }
                    Inventory domain = new Inventory(stock.ProductId, stock.Quantity, stock.ReservedQuantity);
                    domain.ConfirmSale(row.Quantity);
                    stock.ReservedQuantity = domain.ReservedQuantity;
                    row.State = "SOLD";
                }
            }

            if (input.Operation == InventoryOperation.Sell)
            {
                ReservationRules.Ensure(input.Units.Count == rows.Sum(row => row.Quantity));
            }
            return new ProcessOrderInventory_UCOutput(result);
        }, cancellationToken);
    }

    private async Task<InvetoryDbModel> LockStockAsync(Guid productId, CancellationToken cancellationToken)
    {
        var stock = await _db.Invetorys.FromSqlInterpolated($"SELECT * FROM inventory.\"Invetory\" WHERE \"ProductId\" = {productId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);
        ReservationRules.Ensure(stock != null);
        return stock!;
    }

    private async Task<List<ProductUnitDbModel>> LoadUnitsAsync(Guid productId, List<string> serials, CancellationToken cancellationToken)
    {
        List<ProductUnitDbModel> units = await _db.ProductUnits.Where(unit => unit.ProductId == productId && serials.Contains(unit.SerialNumber)).ToListAsync(cancellationToken);
        ReservationRules.Ensure(units.Count == serials.Count);
        return units;
    }
}

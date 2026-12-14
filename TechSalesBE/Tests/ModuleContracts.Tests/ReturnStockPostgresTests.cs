using InventoryModule.Contracts;
using InventoryModule.Domain.Enums;
using InventoryModule.Infrastructure.Persistence;
using InventoryModule.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class ReturnStockPostgresTests
{
    [RealContractsPostgresFact]
    public async Task Concurrent_same_operation_returns_one_receipt_and_increments_stock_once()
    {
        await using RealContractDatabase store = await RealContractDatabase.CreateAsync();
        Guid product = Guid.NewGuid();
        Guid operation = Guid.NewGuid();
        await using (AsyncServiceScope scope = store.Services.CreateAsyncScope())
        {
            InventoryDbContext db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
            db.ProductUnits.Add(new ProductUnitDbModel { ProductId = product, SerialNumber = "PG-RETURN", Status = ProductUnitStatus.SOLD });
            await db.SaveChangesAsync();
        }
        async Task<ReturnInventoryReceipt> ReceiveAsync()
        {
            await using AsyncServiceScope scope = store.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<IReturnInventory>().ReceiveAsync(operation, product, "PG-RETURN", "IN_STOCK");
        }
        ReturnInventoryReceipt[] results = await Task.WhenAll(ReceiveAsync(), ReceiveAsync()).WaitAsync(TimeSpan.FromSeconds(20));
        Assert.Equal(results[0], results[1]);
        await using AsyncServiceScope verify = store.Services.CreateAsyncScope();
        InventoryDbContext database = verify.ServiceProvider.GetRequiredService<InventoryDbContext>();
        Assert.Equal(1, (await database.Invetorys.SingleAsync()).Quantity);
        Assert.Equal(1, await database.Set<ReturnStockOperationDbModel>().CountAsync());
        await Assert.ThrowsAsync<CommonModule.BusinessExceptions.BusinessException>(() => verify.ServiceProvider.GetRequiredService<IReturnInventory>()
            .ReceiveAsync(operation, product, "PG-RETURN", "DAMAGED"));
    }

    [RealContractsPostgresFact]
    public async Task Different_operations_for_the_same_product_do_not_lose_stock_increments()
    {
        await using RealContractDatabase store = await RealContractDatabase.CreateAsync();
        Guid product = Guid.NewGuid();
        await using (AsyncServiceScope scope = store.Services.CreateAsyncScope())
        {
            InventoryDbContext db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
            foreach (string serial in new[] { "PG-A", "PG-B" })
            {
                db.ProductUnits.Add(new ProductUnitDbModel { ProductId = product, SerialNumber = serial, Status = ProductUnitStatus.SOLD });
            }
            await db.SaveChangesAsync();
        }
        async Task ReceiveAsync(string serial)
        {
            await using AsyncServiceScope scope = store.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IReturnInventory>().ReceiveAsync(Guid.NewGuid(), product, serial, "IN_STOCK");
        }
        await Task.WhenAll(ReceiveAsync("PG-A"), ReceiveAsync("PG-B")).WaitAsync(TimeSpan.FromSeconds(20));
        await using AsyncServiceScope verify = store.Services.CreateAsyncScope();
        InventoryDbContext database = verify.ServiceProvider.GetRequiredService<InventoryDbContext>();
        Assert.Equal(2, (await database.Invetorys.SingleAsync()).Quantity);
        Assert.Equal(2, await database.Set<ReturnStockOperationDbModel>().CountAsync());
    }
}

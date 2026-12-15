using InventoryModule.Contracts;
using InventoryModule.Domain.Enums;
using InventoryModule.Infrastructure.Persistence;
using InventoryModule.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PromotionModule.Contracts;
using PromotionModule.Infrastructure.Persistence;
using PromotionModule.Infrastructure.Persistence.Models;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class RealWriteContractTests
{
    [RealContractsPostgresFact]
    public async Task Cart_removes_only_purchased_quantity_for_the_correct_customer()
    {
        await using RealContractDatabase store = await RealContractDatabase.CreateAsync();
        Guid customer = Guid.NewGuid();
        Guid otherCustomer = Guid.NewGuid();
        Guid product = Guid.NewGuid();
        Guid otherProduct = Guid.NewGuid();
        await using var scope = store.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CartModule.Infrastructure.Persistence.CartDbContext>();
        var first = new CartModule.Infrastructure.Persistence.Models.CartDbModel { Id = Guid.NewGuid(), UserId = customer };
        var second = new CartModule.Infrastructure.Persistence.Models.CartDbModel { Id = Guid.NewGuid(), UserId = otherCustomer };
        db.Carts.AddRange(first, second);
        foreach (var cart in new[] { first, second })
        {
            db.CartItems.Add(new CartModule.Infrastructure.Persistence.Models.CartItemDbModel
            {
                CartId = cart.Id, ProductId = product, Quantity = 5, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
            });
        }
        db.CartItems.Add(new CartModule.Infrastructure.Persistence.Models.CartItemDbModel
        {
            CartId = first.Id, ProductId = otherProduct, Quantity = 1, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();
        var contract = scope.ServiceProvider.GetRequiredService<CartModule.Contracts.IPurchasedCartItems>();
        await contract.RemoveAsync(customer, new List<CartModule.Contracts.PurchasedCartItem>
        {
            new CartModule.Contracts.PurchasedCartItem(product, 2), new CartModule.Contracts.PurchasedCartItem(otherProduct, 1)
        });
        Assert.Equal(3, await db.CartItems.Where(row => row.CartId == first.Id && row.ProductId == product).Select(row => row.Quantity).SingleAsync());
        Assert.False(await db.CartItems.AnyAsync(row => row.CartId == first.Id && row.ProductId == otherProduct));
        Assert.Equal(5, await db.CartItems.Where(row => row.CartId == second.Id).Select(row => row.Quantity).SingleAsync());
    }

    [RealContractsPostgresFact]
    public async Task Inventory_reserves_quantity_allocates_on_approval_and_sells_once_across_scopes()
    {
        await using RealContractDatabase store = await RealContractDatabase.CreateAsync();
        Guid product = Guid.NewGuid();
        Guid order = Guid.NewGuid();
        await using (var scope = store.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
            db.Invetorys.Add(new InvetoryDbModel { ProductId = product, Quantity = 2 });
            db.ProductUnits.AddRange(new ProductUnitDbModel { ProductId = product, SerialNumber = "REAL-1", Status = ProductUnitStatus.IN_STOCK },
                new ProductUnitDbModel { ProductId = product, SerialNumber = "REAL-2", Status = ProductUnitStatus.IN_STOCK });
            await db.SaveChangesAsync();
            var inventory = scope.ServiceProvider.GetRequiredService<IOrderInventory>();
            var items = new List<OrderStockItem> { new OrderStockItem(product, 1) };
            await inventory.ReserveAsync(order, items);
            await inventory.ReserveAsync(order, items);
            var stock = await db.Invetorys.AsNoTracking().SingleAsync();
            Assert.Equal(1, stock.Quantity);
            Assert.Equal(1, stock.ReservedQuantity);
            Assert.Equal(2, await db.ProductUnits.CountAsync(unit => unit.Status == ProductUnitStatus.IN_STOCK));
        }
        List<OrderStockUnit> allocated;
        await using (var scope = store.Services.CreateAsyncScope())
        {
            var inventory = scope.ServiceProvider.GetRequiredService<IOrderInventory>();
            await Assert.ThrowsAnyAsync<Exception>(() => inventory.AllocateAsync(order,
                new List<OrderStockUnit> { new OrderStockUnit(product, "DOES-NOT-EXIST") }));
            allocated = new List<OrderStockUnit> { new OrderStockUnit(product, "REAL-2") };
            await inventory.AllocateAsync(order, allocated);
            Assert.Equal("REAL-2", Assert.Single(allocated).SerialNumber);
            await inventory.AllocateAsync(order, allocated);
            await Assert.ThrowsAnyAsync<Exception>(() => inventory.AllocateAsync(order,
                new List<OrderStockUnit> { new OrderStockUnit(product, "REAL-1") }));
        }
        await using (var scope = store.Services.CreateAsyncScope())
        {
            var inventory = scope.ServiceProvider.GetRequiredService<IOrderInventory>();
            await inventory.SellAsync(order, allocated);
            await inventory.SellAsync(order, allocated);
            var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
            Assert.Equal(0, (await db.Invetorys.SingleAsync()).ReservedQuantity);
            Assert.Equal(1, await db.ProductUnits.CountAsync(unit => unit.Status == ProductUnitStatus.SOLD));
            await Assert.ThrowsAnyAsync<Exception>(() => inventory.ReleaseAsync(order));
        }
    }

    [RealContractsPostgresFact]
    public async Task Voucher_last_use_is_atomic_and_restore_is_repeatable()
    {
        await using RealContractDatabase store = await RealContractDatabase.CreateAsync();
        Guid voucher = Guid.NewGuid();
        Guid customer = Guid.NewGuid();
        Guid firstOrder = Guid.NewGuid();
        Guid secondOrder = Guid.NewGuid();
        await using (var scope = store.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PromotionDbContext>();
            db.Vouchers.Add(new VoucherDbModel { Id = voucher, Code = "REAL", Type = PromotionModule.Domain.Enums.VoucherType.PERCENT,
                Value = 10, IsActive = true, MaxUsage = 1, UsedCount = 0 });
            await db.SaveChangesAsync();
        }
        async Task<bool> TryUseAsync(Guid order)
        {
            await using var scope = store.Services.CreateAsyncScope();
            try
            {
                await scope.ServiceProvider.GetRequiredService<IOrderVouchers>().UseAsync(voucher, order, customer, 100000, 10000);
                return true;
            }
            catch (CommonModule.Domain.Exceptions.DomainException)
            {
                return false;
            }
        }
        bool[] outcomes = await Task.WhenAll(TryUseAsync(firstOrder), TryUseAsync(secondOrder));
        Assert.Single(outcomes, value => value);
        Guid winner = outcomes[0] ? firstOrder : secondOrder;
        await using (var scope = store.Services.CreateAsyncScope())
        {
            var contract = scope.ServiceProvider.GetRequiredService<IOrderVouchers>();
            await contract.UseAsync(voucher, winner, customer, 100000, 10000);
            Assert.Equal(1, (await contract.GetAsync("real"))!.UsedCount);
            await contract.RestoreAsync(winner);
            await contract.RestoreAsync(winner);
            Assert.Equal(0, (await contract.GetAsync("REAL"))!.UsedCount);
            await Assert.ThrowsAsync<CommonModule.BusinessExceptions.BusinessException>(() => contract.UseAsync(voucher, winner, customer, 100000, 10000));
        }
    }
}

internal sealed class RealContractsPostgresFactAttribute : FactAttribute
{
    internal const string Variable = "TECHSALES_TEST_POSTGRES";

    public RealContractsPostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(Variable)))
        {
            Skip = $"Set {Variable} to a PostgreSQL test server with CREATE DATABASE permission; each test uses an isolated database.";
        }
    }
}

internal sealed class RealContractDatabase : IAsyncDisposable
{
    private readonly string _admin;
    private readonly string _database;
    public ServiceProvider Services { get; }

    private RealContractDatabase(string admin, string database, ServiceProvider services)
    {
        _admin = admin;
        _database = database;
        Services = services;
    }

    public static async Task<RealContractDatabase> CreateAsync()
    {
        var connection = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable(RealContractsPostgresFactAttribute.Variable)) { Pooling = false };
        string adminConnection = connection.ConnectionString;
        string name = "contracts_test_" + Guid.NewGuid().ToString("N");
        await using var admin = new NpgsqlConnection(adminConnection);
        await admin.OpenAsync();
        await using var create = new NpgsqlCommand($"CREATE DATABASE \"{name}\"", admin);
        await create.ExecuteNonQueryAsync();
        connection.Database = name;
        var services = new ServiceCollection();
        services.AddLogging();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["INVENTORY:DbConnectionString"] = connection.ConnectionString,
            ["PROMOTION:DbConnectionString"] = connection.ConnectionString,
            ["CART:DbConnectionString"] = connection.ConnectionString
        }).Build();
        InventoryModule.Presentation.ModuleRegistration.ModuleRegistration.RegisterModule(services, configuration);
        PromotionModule.Presentation.ModuleRegistration.ModuleRegistration.RegisterModule(services, configuration);
        CartModule.Presentation.ModuleRegistration.ModuleRegistration.RegisterModule(services, configuration);
        var store = new RealContractDatabase(adminConnection, name, services.BuildServiceProvider());
        try
        {
            await using var scope = store.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<InventoryDbContext>().Database.MigrateAsync();
            await scope.ServiceProvider.GetRequiredService<PromotionDbContext>().Database.MigrateAsync();
            await scope.ServiceProvider.GetRequiredService<CartModule.Infrastructure.Persistence.CartDbContext>().Database.MigrateAsync();
            return store;
        }
        catch
        {
            await store.DisposeAsync();
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await Services.DisposeAsync();
        await using var admin = new NpgsqlConnection(_admin);
        await admin.OpenAsync();
        await using var drop = new NpgsqlCommand($"DROP DATABASE \"{_database}\" WITH (FORCE)", admin);
        await drop.ExecuteNonQueryAsync();
    }
}

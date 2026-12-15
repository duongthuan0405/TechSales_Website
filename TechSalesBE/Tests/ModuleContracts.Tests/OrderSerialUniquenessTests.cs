using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderingModule.Domain.Enums;
using OrderingModule.Infrastructure.Persistence;
using OrderingModule.Infrastructure.Persistence.Models;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class OrderSerialUniquenessTests
{
    [Fact]
    public async Task Active_serial_cannot_be_assigned_to_two_orders_for_the_same_product()
    {
        await using OrderSqliteStore store = await OrderSqliteStore.CreateAsync();
        Guid productId = Guid.NewGuid();
        Guid firstOrderId = await store.AddOrderAsync(Guid.NewGuid(), OrderStatus.APPROVED,
            DateTimeOffset.UtcNow, productId: productId);
        Guid secondOrderId = await store.AddOrderAsync(Guid.NewGuid(), OrderStatus.APPROVED,
            DateTimeOffset.UtcNow, productId: productId);
        store.Db.OrderItemUnits.Add(new OrderItemUnitDbModel
        {
            OrderId = firstOrderId, ProductId = productId, SerialNumber = "SERIAL-1", IsActive = true
        });
        await store.Db.SaveChangesAsync();
        store.Db.OrderItemUnits.Add(new OrderItemUnitDbModel
        {
            OrderId = secondOrderId, ProductId = productId, SerialNumber = "SERIAL-1", IsActive = true
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => store.Db.SaveChangesAsync());
    }

    [Fact]
    public async Task Inactive_cancelled_history_is_retained_when_the_serial_is_reused()
    {
        await using OrderSqliteStore store = await OrderSqliteStore.CreateAsync();
        Guid productId = Guid.NewGuid();
        Guid cancelledOrderId = await store.AddOrderAsync(Guid.NewGuid(), OrderStatus.CANCELLED,
            DateTimeOffset.UtcNow, productId: productId);
        Guid activeOrderId = await store.AddOrderAsync(Guid.NewGuid(), OrderStatus.APPROVED,
            DateTimeOffset.UtcNow, productId: productId);
        store.Db.OrderItemUnits.AddRange(
            new OrderItemUnitDbModel
            {
                OrderId = cancelledOrderId, ProductId = productId, SerialNumber = "REUSED", IsActive = false
            },
            new OrderItemUnitDbModel
            {
                OrderId = activeOrderId, ProductId = productId, SerialNumber = "REUSED", IsActive = true
            });

        await store.Db.SaveChangesAsync();
        store.Db.ChangeTracker.Clear();

        Assert.Equal(2, await store.Db.OrderItemUnits.CountAsync(unit => unit.SerialNumber == "REUSED"));
        Assert.Equal(1, await store.Db.OrderItemUnits.CountAsync(unit => unit.SerialNumber == "REUSED" && unit.IsActive));
        Assert.Equal("REUSED", Assert.Single(
            await store.Repository.GetItemsByOrderIdAsync(cancelledOrderId, default)).SerialNumbers.Single());
    }

    [Fact]
    public async Task Same_serial_text_on_different_products_does_not_conflict()
    {
        await using OrderSqliteStore store = await OrderSqliteStore.CreateAsync();
        Guid firstProduct = Guid.NewGuid();
        Guid secondProduct = Guid.NewGuid();
        Guid firstOrder = await store.AddOrderAsync(Guid.NewGuid(), OrderStatus.APPROVED,
            DateTimeOffset.UtcNow, productId: firstProduct);
        Guid secondOrder = await store.AddOrderAsync(Guid.NewGuid(), OrderStatus.APPROVED,
            DateTimeOffset.UtcNow, productId: secondProduct);
        store.Db.OrderItemUnits.AddRange(
            new OrderItemUnitDbModel { OrderId = firstOrder, ProductId = firstProduct, SerialNumber = "SHARED-TEXT" },
            new OrderItemUnitDbModel { OrderId = secondOrder, ProductId = secondProduct, SerialNumber = "SHARED-TEXT" });

        await store.Db.SaveChangesAsync();

        Assert.Equal(2, await store.Db.OrderItemUnits.CountAsync());
    }

    [Fact]
    public void Ordering_model_matches_its_migration_snapshot()
    {
        DbContextOptions<OrderingDbContext> options = new DbContextOptionsBuilder<OrderingDbContext>()
            .UseNpgsql("Host=unused;Database=unused")
            .Options;
        using OrderingDbContext db = new OrderingDbContext(options);

        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public void Postgres_migration_script_includes_history_backfill_and_active_assignment_guards()
    {
        DbContextOptions<OrderingDbContext> options = new DbContextOptionsBuilder<OrderingDbContext>()
            .UseNpgsql("Host=unused;Database=unused")
            .Options;
        using OrderingDbContext db = new OrderingDbContext(options);

        string script = db.GetService<IMigrator>().GenerateScript(
            "20261116143034_CREATE_Db", "20261202090222_AddActiveOrderSerialUniqueness",
            MigrationsSqlGenerationOptions.Idempotent);

        Assert.Contains("CREATE UNIQUE INDEX \"UX_OrderItemUnit_Active_ProductId_SerialNumber\"", script);
        Assert.Contains("WHERE \"IsActive\"", script);
        Assert.Contains("SET \"IsActive\" = (parent.\"Status\" <> 'CANCELLED')", script);
        Assert.Contains("BEFORE INSERT OR UPDATE ON ordering.\"OrderItemUnit\"", script);
        Assert.Contains("AFTER UPDATE OF \"Status\" ON ordering.\"Order\"", script);
        Assert.DoesNotContain("DELETE FROM", script, StringComparison.OrdinalIgnoreCase);
    }
}

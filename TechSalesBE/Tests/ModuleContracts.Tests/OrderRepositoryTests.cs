using Microsoft.EntityFrameworkCore;
using OrderingModule.Application.Repositories;
using OrderingModule.Domain.Entities;
using OrderingModule.Domain.Enums;
using OrderingModule.Infrastructure.Persistence.Models;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class OrderRepositoryTests
{
    [Fact]
    public async Task Add_stages_order_and_purchase_snapshots_until_explicit_save()
    {
        await using OrderSqliteStore store = await OrderSqliteStore.CreateAsync();
        Guid id = Guid.NewGuid();
        Guid productId = Guid.NewGuid();
        DateTimeOffset purchasedAt = new DateTimeOffset(2026, 12, 2, 8, 0, 0, TimeSpan.Zero);
        Order order = Order.Create(id, Guid.NewGuid(),
            new List<OrderItem> { new OrderItem(id, productId, 100_000, 2) },
            20_000, 10_000, "Địa chỉ lịch sử", purchasedAt);

        await store.Repository.AddAsync(order, default);
        Assert.Equal(0, await store.Db.Orders.CountAsync());
        await store.Repository.SaveChangesAsync(default);
        store.Db.ChangeTracker.Clear();

        Order saved = Assert.IsType<Order>(await store.Repository.GetByIdAsync(id, default));
        Assert.Equal(order.UserId, saved.UserId);
        Assert.Equal(OrderStatus.PENDING, saved.Status);
        Assert.Equal("Địa chỉ lịch sử", saved.ShippingAddressSnapshot);
        Assert.Equal(purchasedAt, saved.CreatedAt);
        Assert.Equal(200_000, saved.TotalProductAmount);
        Assert.Equal(20_000, saved.ShippingFee);
        Assert.Equal(10_000, saved.DiscountAmount);
        Assert.Equal(210_000, saved.TotalAmount);
        OrderItem item = Assert.Single(saved.Items);
        Assert.Equal(productId, item.ProductId);
        Assert.Equal(100_000, item.Price);
        Assert.Equal(2, item.Quantity);
        Assert.Empty(item.SerialNumbers);
        Assert.Empty(store.Db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Detail_reads_each_assigned_serial_while_list_does_not_load_serials()
    {
        await using OrderSqliteStore store = await OrderSqliteStore.CreateAsync();
        Guid customerId = Guid.NewGuid();
        Guid productId = Guid.NewGuid();
        Guid orderId = await store.AddOrderAsync(customerId, OrderStatus.APPROVED, DateTimeOffset.UtcNow,
            productId: productId);
        store.Db.OrderItemUnits.AddRange(
            new OrderItemUnitDbModel { OrderId = orderId, ProductId = productId, SerialNumber = "SERIAL-B" },
            new OrderItemUnitDbModel { OrderId = orderId, ProductId = productId, SerialNumber = "SERIAL-A" });
        await store.Db.SaveChangesAsync();
        store.Db.ChangeTracker.Clear();

        List<OrderItem> items = await store.Repository.GetItemsByOrderIdAsync(orderId, default);
        Assert.Equal(new List<string> { "SERIAL-A", "SERIAL-B" }, Assert.Single(items).SerialNumbers);
        Order detail = Assert.IsType<Order>(await store.Repository.GetByIdAsync(orderId, default));
        Assert.Equal(2, Assert.Single(detail.Items).SerialNumbers.Count);
        OrderPage page = await store.Repository.GetPageAsync(
            new OrderQueryFilter(null, customerId, null, null, null, 1, 20), default);
        Assert.Equal(2, Assert.Single(Assert.Single(page.Items).Items).Quantity);
        Assert.Empty(Assert.Single(Assert.Single(page.Items).Items).SerialNumbers);
        Assert.Empty(store.Db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task AddOrderItemUnits_stages_all_units_until_transaction_owner_saves()
    {
        await using OrderSqliteStore store = await OrderSqliteStore.CreateAsync();
        Guid customerId = Guid.NewGuid();
        Guid productId = Guid.NewGuid();
        Guid orderId = await store.AddOrderAsync(customerId, OrderStatus.APPROVED, DateTimeOffset.UtcNow,
            productId: productId);
        List<OrderItemUnit> units = new List<OrderItemUnit>
        {
            OrderItemUnit.Create(orderId, productId, "SERIAL-1", null),
            OrderItemUnit.Create(orderId, productId, "SERIAL-2", null)
        };

        await store.Repository.AddOrderItemUnitsAsync(units, default);

        Assert.Equal(0, await store.Db.OrderItemUnits.CountAsync());
        Assert.Equal(2, store.Db.ChangeTracker.Entries<OrderItemUnitDbModel>().Count());
        await store.Repository.SaveChangesAsync(default);

        List<OrderItemUnitDbModel> savedUnits = await store.Db.OrderItemUnits
            .AsNoTracking()
            .OrderBy(unit => unit.SerialNumber)
            .ToListAsync();
        Assert.Equal(new List<string> { "SERIAL-1", "SERIAL-2" },
            savedUnits.Select(unit => unit.SerialNumber).ToList());
        Assert.All(savedUnits, unit =>
        {
            Assert.Equal(orderId, unit.OrderId);
            Assert.Equal(productId, unit.ProductId);
            Assert.Null(unit.Status);
        });
    }

    [Fact]
    public async Task Missing_order_and_items_return_null_or_empty()
    {
        await using OrderSqliteStore store = await OrderSqliteStore.CreateAsync();
        Assert.Null(await store.Repository.GetByIdAsync(Guid.NewGuid(), default));
        Assert.Empty(await store.Repository.GetItemsByOrderIdAsync(Guid.NewGuid(), default));
    }

    [Fact]
    public async Task Ownership_and_status_are_filtered_before_count_and_paging_with_stable_sort()
    {
        await using OrderSqliteStore store = await OrderSqliteStore.CreateAsync();
        Guid customerId = Guid.NewGuid();
        DateTimeOffset time = new DateTimeOffset(2026, 12, 2, 8, 0, 0, TimeSpan.Zero);
        Guid firstId = Guid.Parse("00000000-0000-0000-0000-000000000001");
        Guid secondId = Guid.Parse("00000000-0000-0000-0000-000000000002");
        await store.AddOrderAsync(customerId, OrderStatus.PENDING, time, firstId);
        await store.AddOrderAsync(customerId, OrderStatus.PENDING, time, secondId);
        await store.AddOrderAsync(customerId, OrderStatus.CANCELLED, time.AddHours(1));
        await store.AddOrderAsync(Guid.NewGuid(), OrderStatus.PENDING, time.AddHours(2));

        OrderPage first = await store.Repository.GetPageAsync(
            new OrderQueryFilter(null, customerId, OrderStatus.PENDING, null, null, 1, 1), default);
        OrderPage second = await store.Repository.GetPageAsync(
            new OrderQueryFilter(null, customerId, OrderStatus.PENDING, null, null, 2, 1), default);
        Assert.Equal(2, first.TotalCount);
        Assert.Equal(2, second.TotalCount);
        Assert.Equal(secondId, Assert.Single(first.Items).Id);
        Assert.Equal(firstId, Assert.Single(second.Items).Id);
    }

    [Fact]
    public async Task Management_order_customer_status_and_time_filters_are_combined_before_count()
    {
        await using OrderSqliteStore store = await OrderSqliteStore.CreateAsync();
        Guid customerId = Guid.NewGuid();
        DateTimeOffset time = new DateTimeOffset(2026, 12, 2, 8, 0, 0, TimeSpan.Zero);
        Guid expectedId = await store.AddOrderAsync(customerId, OrderStatus.DELIVERED, time);
        await store.AddOrderAsync(customerId, OrderStatus.DELIVERED, time.AddDays(-2));
        await store.AddOrderAsync(customerId, OrderStatus.SHIPPING, time);
        await store.AddOrderAsync(Guid.NewGuid(), OrderStatus.DELIVERED, time);

        OrderPage page = await store.Repository.GetPageAsync(new OrderQueryFilter(
            expectedId, customerId, OrderStatus.DELIVERED, time.AddHours(-1), time.AddHours(1), 1, 20), default);
        Assert.Equal(1, page.TotalCount);
        Assert.Equal(expectedId, Assert.Single(page.Items).Id);

        OrderPage outsideRange = await store.Repository.GetPageAsync(new OrderQueryFilter(
            expectedId, customerId, OrderStatus.DELIVERED, time.AddDays(1), null, 1, 20), default);
        Assert.Equal(0, outsideRange.TotalCount);
        Assert.Empty(outsideRange.Items);
    }

    [Fact]
    public async Task Lock_and_update_reject_missing_transaction_or_missing_lock()
    {
        await using OrderSqliteStore store = await OrderSqliteStore.CreateAsync();
        Guid orderId = await store.AddOrderAsync(Guid.NewGuid(), OrderStatus.PENDING, DateTimeOffset.UtcNow);
        Order order = Assert.IsType<Order>(await store.Repository.GetByIdAsync(orderId, default));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => store.Repository.GetByIdForUpdateAsync(orderId, default));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => store.Repository.UpdateAsync(order, default));

        await using var transaction = await store.Db.Database.BeginTransactionAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => store.Repository.UpdateAsync(order, default));
        await Assert.ThrowsAsync<NotSupportedException>(
            () => store.Repository.GetByIdForUpdateAsync(orderId, default));
        await transaction.RollbackAsync();
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using OrderingModule.Domain.Entities;
using OrderingModule.Infrastructure.Services;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class OrderingTransactionTests
{
    [Fact]
    public async Task Failure_rolls_back_flushed_rows_preserves_error_and_allows_clean_retry_in_same_scope()
    {
        await using OrderSqliteStore store = await OrderSqliteStore.CreateAsync();
        ExecuteAtomically transaction = new ExecuteAtomically(store.Db, NullLogger<ExecuteAtomically>.Instance);
        InvalidOperationException failure = new InvalidOperationException("Simulated business failure after flushing.");
        Order failedOrder = Purchase();

        InvalidOperationException thrown = await Assert.ThrowsAsync<InvalidOperationException>(
            () => transaction.ExecuteAtomicallyAsync<Order>(async () =>
            {
                await store.Repository.AddAsync(failedOrder, default);
                await store.Repository.SaveChangesAsync(default);
                throw failure;
            }, default));

        Assert.Same(failure, thrown);
        Assert.Empty(store.Db.ChangeTracker.Entries());
        Assert.Equal(0, await store.Db.Orders.CountAsync());

        Order nextOrder = Purchase();
        await transaction.ExecuteAtomicallyAsync(async () =>
        {
            await store.Repository.AddAsync(nextOrder, default);
            return nextOrder;
        }, default);

        Assert.Equal(nextOrder.Id, (await store.Db.Orders.SingleAsync()).Id);
        Assert.Equal(1, await store.Db.OrderItems.CountAsync());
    }

    [Fact]
    public async Task Nested_transaction_owners_are_rejected_and_outer_work_is_rolled_back()
    {
        await using OrderSqliteStore store = await OrderSqliteStore.CreateAsync();
        ExecuteAtomically transaction = new ExecuteAtomically(store.Db, NullLogger<ExecuteAtomically>.Instance);
        await Assert.ThrowsAsync<InvalidOperationException>(() => transaction.ExecuteAtomicallyAsync(async () =>
        {
            await store.Repository.AddAsync(Purchase(), default);
            return await transaction.ExecuteAtomicallyAsync(() => Task.FromResult(true), default);
        }, default));

        Assert.Equal(0, await store.Db.Orders.CountAsync());
        Assert.Empty(store.Db.ChangeTracker.Entries());
    }

    private static Order Purchase()
    {
        Guid orderId = Guid.NewGuid();
        List<OrderItem> items = new List<OrderItem>
        {
            new OrderItem(orderId, Guid.NewGuid(), 100_000, 2)
        };
        return Order.Create(orderId, Guid.NewGuid(), items, 20_000, 10_000,
            "Nguyễn Văn A | 0901234567 | Địa chỉ lúc mua", DateTimeOffset.UtcNow);
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using OrderingModule.Domain.Entities;
using OrderingModule.Domain.Enums;
using OrderingModule.Infrastructure.Persistence;
using OrderingModule.Infrastructure.Persistence.Models;
using OrderingModule.Infrastructure.Repositories;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class OrderPostgresTests
{
    [OrderPostgresFact]
    public async Task Row_lock_serializes_updates_and_reloads_the_committed_state()
    {
        await using PostgresStore store = await PostgresStore.CreateAsync();
        Guid orderId = await store.AddOrderAsync(Guid.NewGuid());
        await using OrderingDbContext first = store.CreateContext("first");
        await using OrderingDbContext second = store.CreateContext("waiting");
        OrderRepository firstRepository = new OrderRepository(first);
        OrderRepository secondRepository = new OrderRepository(second);
        await using IDbContextTransaction firstTransaction = await first.Database.BeginTransactionAsync();
        Order original = Assert.IsType<Order>(await firstRepository.GetByIdForUpdateAsync(orderId, default));
        await using IDbContextTransaction secondTransaction = await second.Database.BeginTransactionAsync();

        Task<Order?> waitingRead = secondRepository.GetByIdForUpdateAsync(orderId, default);
        await store.WaitForLockAsync("waiting");
        Assert.False(waitingRead.IsCompleted);

        Order updated = new Order(original.Id, Guid.NewGuid(), OrderStatus.APPROVED,
            700_000, 30_000, 0, 730_000, "Không được ghi đè snapshot", original.CreatedAt,
            DateTimeOffset.UtcNow, new List<OrderItem>());
        await firstRepository.UpdateAsync(updated, default);
        await firstRepository.SaveChangesAsync(default);
        await firstTransaction.CommitAsync();

        Order reread = Assert.IsType<Order>(await waitingRead.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal(OrderStatus.APPROVED, reread.Status);
        Assert.Equal(original.UserId, reread.UserId);
        Assert.Equal(original.TotalAmount, reread.TotalAmount);
        Assert.Equal(original.ShippingAddressSnapshot, reread.ShippingAddressSnapshot);
        Assert.Equal(original.Items.Single().Price, reread.Items.Single().Price);
        await secondTransaction.RollbackAsync();

        await using IDbContextTransaction nextTransaction = await first.Database.BeginTransactionAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => firstRepository.UpdateAsync(updated, default));
        await nextTransaction.RollbackAsync();
    }

    [OrderPostgresFact]
    public async Task Triggers_derive_active_flags_release_on_cancel_and_preserve_reusable_history()
    {
        await using PostgresStore store = await PostgresStore.CreateAsync();
        Guid productId = Guid.NewGuid();
        Guid firstOrderId = await store.AddOrderAsync(productId);
        Guid secondOrderId = await store.AddOrderAsync(productId);
        await using OrderingDbContext db = store.CreateContext("serial");

        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO ordering."OrderItemUnit" ("OrderId", "ProductId", "SerialNumber", "IsActive")
            VALUES ({firstOrderId}, {productId}, 'SERIAL-REUSE', false)
            """);
        Assert.True(await db.OrderItemUnits.Where(unit => unit.OrderId == firstOrderId)
            .Select(unit => unit.IsActive).SingleAsync());

        await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO ordering."OrderItemUnit" ("OrderId", "ProductId", "SerialNumber")
            VALUES ({secondOrderId}, {productId}, 'SERIAL-REUSE')
            """));

        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE ordering."Order" SET "Status" = 'CANCELLED' WHERE "Id" = {firstOrderId}
            """);
        Assert.False(await db.OrderItemUnits.Where(unit => unit.OrderId == firstOrderId)
            .Select(unit => unit.IsActive).SingleAsync());
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO ordering."OrderItemUnit" ("OrderId", "ProductId", "SerialNumber")
            VALUES ({secondOrderId}, {productId}, 'SERIAL-REUSE')
            """);
        Assert.Equal(2, await db.OrderItemUnits.CountAsync(unit => unit.SerialNumber == "SERIAL-REUSE"));
        Assert.Equal(1, await db.OrderItemUnits.CountAsync(unit => unit.SerialNumber == "SERIAL-REUSE" && unit.IsActive));

        // A direct attempt to reactivate history cannot bypass the unique active-assignment constraint.
        PostgresException conflict = await Assert.ThrowsAsync<PostgresException>(
            () => db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE ordering."Order" SET "Status" = 'APPROVED' WHERE "Id" = {firstOrderId}
                """));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, conflict.SqlState);
        Assert.Equal(OrderStatus.CANCELLED, await db.Orders.Where(order => order.Id == firstOrderId)
            .Select(order => order.Status).SingleAsync());
    }

    [OrderPostgresFact]
    public async Task Concurrent_serial_assignment_allows_only_one_active_order()
    {
        await using PostgresStore store = await PostgresStore.CreateAsync();
        Guid productId = Guid.NewGuid();
        Guid firstOrderId = await store.AddOrderAsync(productId);
        Guid secondOrderId = await store.AddOrderAsync(productId);
        await using OrderingDbContext first = store.CreateContext("assign-first");
        await using OrderingDbContext second = store.CreateContext("assign-waiting");
        await using IDbContextTransaction firstTransaction = await first.Database.BeginTransactionAsync();
        await using IDbContextTransaction secondTransaction = await second.Database.BeginTransactionAsync();
        first.OrderItemUnits.Add(new OrderItemUnitDbModel
        {
            OrderId = firstOrderId, ProductId = productId, SerialNumber = "RACE"
        });
        await first.SaveChangesAsync();
        second.OrderItemUnits.Add(new OrderItemUnitDbModel
        {
            OrderId = secondOrderId, ProductId = productId, SerialNumber = "RACE"
        });

        Task<int> competingSave = second.SaveChangesAsync();
        await store.WaitForLockAsync("assign-waiting");
        Assert.False(competingSave.IsCompleted);
        await firstTransaction.CommitAsync();

        DbUpdateException error = await Assert.ThrowsAsync<DbUpdateException>(
            () => competingSave.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(error.InnerException).SqlState);
        await secondTransaction.RollbackAsync();
        await using OrderingDbContext verify = store.CreateContext("verify");
        Assert.Equal(1, await verify.OrderItemUnits.CountAsync(unit => unit.SerialNumber == "RACE" && unit.IsActive));
    }

    [OrderPostgresFact]
    public async Task Migration_rejects_duplicate_active_history_without_deleting_assignments()
    {
        await using PostgresStore store = await PostgresStore.CreateAsync("20261116143034_CREATE_Db");
        Guid productId = Guid.NewGuid();
        Guid firstOrderId = await store.AddOrderAsync(productId);
        Guid secondOrderId = await store.AddOrderAsync(productId);
        await using OrderingDbContext db = store.CreateContext("preflight");
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO ordering."OrderItemUnit" ("OrderId", "ProductId", "SerialNumber")
            VALUES ({firstOrderId}, {productId}, 'OLD-DUPLICATE'), ({secondOrderId}, {productId}, 'OLD-DUPLICATE')
            """);

        PostgresException error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.MigrateAsync());
        Assert.Equal(PostgresErrorCodes.UniqueViolation, error.SqlState);
        int count = await db.Database.SqlQuery<int>($"""
            SELECT COUNT(*)::integer AS "Value" FROM ordering."OrderItemUnit" WHERE "SerialNumber" = 'OLD-DUPLICATE'
            """).SingleAsync();
        Assert.Equal(2, count);
    }

    private sealed class PostgresStore : IAsyncDisposable
    {
        private readonly string _maintenanceConnection;
        private readonly string _databaseConnection;
        private readonly string _databaseName;

        private PostgresStore(string maintenanceConnection, string databaseConnection, string databaseName)
        {
            _maintenanceConnection = maintenanceConnection;
            _databaseConnection = databaseConnection;
            _databaseName = databaseName;
        }

        public static async Task<PostgresStore> CreateAsync(string? targetMigration = null)
        {
            string setting = Environment.GetEnvironmentVariable(OrderPostgresFactAttribute.ConnectionVariable)!;
            NpgsqlConnectionStringBuilder connection = new NpgsqlConnectionStringBuilder(setting)
            {
                Pooling = false,
                Timeout = 5,
                CommandTimeout = 15
            };
            string maintenance = connection.ConnectionString;
            string databaseName = "ordering_test_" + Guid.NewGuid().ToString("N");
            connection.Database = databaseName;
            PostgresStore store = new PostgresStore(maintenance, connection.ConnectionString, databaseName);
            await using NpgsqlConnection admin = new NpgsqlConnection(maintenance);
            await admin.OpenAsync();
            await using NpgsqlCommand create = new NpgsqlCommand($"""CREATE DATABASE "{databaseName}" """, admin);
            await create.ExecuteNonQueryAsync();
            try
            {
                await using OrderingDbContext db = store.CreateContext("migrate");
                IMigrator migrator = db.GetService<IMigrator>();
                await migrator.MigrateAsync(targetMigration);
                return store;
            }
            catch
            {
                await store.DisposeAsync();
                throw;
            }
        }

        public OrderingDbContext CreateContext(string purpose)
        {
            NpgsqlConnectionStringBuilder connection = new NpgsqlConnectionStringBuilder(_databaseConnection)
            {
                ApplicationName = _databaseName + "_" + purpose
            };
            DbContextOptions<OrderingDbContext> options = new DbContextOptionsBuilder<OrderingDbContext>()
                .UseNpgsql(connection.ConnectionString,
                    postgres => postgres.MigrationsHistoryTable("__EFMigrationsHistory", OrderingDbContext.Schema))
                .Options;
            return new OrderingDbContext(options);
        }

        public async Task<Guid> AddOrderAsync(Guid productId)
        {
            await using OrderingDbContext db = CreateContext("seed");
            Guid orderId = Guid.NewGuid();
            db.Orders.Add(new OrderDbModel
            {
                Id = orderId,
                UserId = Guid.NewGuid(),
                Status = OrderStatus.APPROVED,
                TotalProductAmount = 100_000,
                ShippingFee = 20_000,
                TotalAmount = 120_000,
                ShippingAddressSnapshot = "Snapshot giữ nguyên",
                CreatedAt = DateTimeOffset.UtcNow,
                Items = new List<OrderItemDbModel>
                {
                    new OrderItemDbModel { OrderId = orderId, ProductId = productId, Price = 100_000, Quantity = 1 }
                }
            });
            await db.SaveChangesAsync();
            return orderId;
        }

        public async Task WaitForLockAsync(string purpose)
        {
            await using NpgsqlConnection observer = new NpgsqlConnection(_databaseConnection);
            await observer.OpenAsync();
            await using NpgsqlCommand command = new NpgsqlCommand("""
                SELECT EXISTS (SELECT FROM pg_stat_activity WHERE datname = current_database()
                    AND application_name = $1 AND wait_event_type = 'Lock')
                """, observer);
            command.Parameters.Add(new NpgsqlParameter { Value = _databaseName + "_" + purpose });
            using CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            while (!(bool)(await command.ExecuteScalarAsync(timeout.Token))!)
            {
                await Task.Delay(20, timeout.Token);
            }
        }

        public async ValueTask DisposeAsync()
        {
            await using NpgsqlConnection admin = new NpgsqlConnection(_maintenanceConnection);
            await admin.OpenAsync();
            await using NpgsqlCommand drop = new NpgsqlCommand($"""DROP DATABASE "{_databaseName}" """, admin);
            await drop.ExecuteNonQueryAsync();
        }
    }

    public sealed class OrderPostgresFactAttribute : FactAttribute
    {
        internal const string ConnectionVariable = "ORDERING_TEST_POSTGRES";

        public OrderPostgresFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionVariable)))
            {
                Skip = "Set ORDERING_TEST_POSTGRES to run locks/triggers in a newly created disposable PostgreSQL database.";
            }
        }
    }
}

using AfterSaleModule.Application.Ports;
using AfterSaleModule.Application.Services;
using AfterSaleModule.Application.UseCases.CreateReturnTicket;
using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.Exceptions;
using AfterSaleModule.Domain.ValueObjects;
using AfterSaleModule.Infrastructure.Persistence;
using CommonModule.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;
using AfterSaleRegistration = AfterSaleModule.Presentation.ModuleRegistration.ModuleRegistration;

namespace ModuleContracts.Tests;

public sealed class ReturnIntakePostgresTests
{
    [RealContractsPostgresFact]
    public async Task Concurrent_reversed_intakes_wait_for_the_lock_and_only_one_receives_the_serials()
    {
        await using PostgresStore store = await PostgresStore.CreateAsync();
        store.Data.PauseFirstLookup = true;
        Task<CreateReturnTicket_UCOutput> first = store.CreateTicketAsync(reverse: false);
        try
        {
            await store.Data.LookupEntered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Task<CreateReturnTicket_UCOutput> second = store.CreateTicketAsync(reverse: true);
            await store.WaitForLockAsync();
            Assert.False(second.IsCompleted);
            store.Data.ReleaseLookup.TrySetResult(true);
            CreateReturnTicket_UCOutput created = await first.WaitAsync(TimeSpan.FromSeconds(10));
            DomainException conflict = await Assert.ThrowsAsync<DomainException>(async () => await second.WaitAsync(TimeSpan.FromSeconds(10)));
            Assert.Equal(DomainExceptionCode.ReturnUnitUnavailable, conflict.Code);
            await using AsyncServiceScope scope = store.Services.CreateAsyncScope();
            AfterSaleDbContext db = scope.ServiceProvider.GetRequiredService<AfterSaleDbContext>();
            Assert.Equal(1, await db.ReturnTickets.CountAsync());
            Assert.Equal(2, await db.ReturnTicketItems.CountAsync());
            Assert.Equal(created.Id, (await db.ReturnTickets.SingleAsync()).Id);
        }
        finally
        {
            store.Data.ReleaseLookup.TrySetResult(true);
        }
    }

    [RealContractsPostgresFact]
    public async Task Rollback_after_sql_writes_removes_every_row_and_releases_advisory_locks()
    {
        await using PostgresStore store = await PostgresStore.CreateAsync();
        store.SaveFailure.FailAfterSave = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.CreateTicketAsync(reverse: false));
        await using (AsyncServiceScope scope = store.Services.CreateAsyncScope())
        {
            AfterSaleDbContext db = scope.ServiceProvider.GetRequiredService<AfterSaleDbContext>();
            Assert.Equal(0, await db.ReturnTickets.CountAsync());
            Assert.Equal(0, await db.ReturnTicketItems.CountAsync());
        }
        store.SaveFailure.FailAfterSave = false;
        CreateReturnTicket_UCOutput created = await store.CreateTicketAsync(reverse: true).WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(2, created.Items.Count);
    }

    [RealContractsPostgresFact]
    public async Task Cancelling_a_lock_wait_does_not_leave_a_partial_ticket_or_orphan_lock()
    {
        await using PostgresStore store = await PostgresStore.CreateAsync();
        store.Data.PauseFirstLookup = true;
        Task<CreateReturnTicket_UCOutput> first = store.CreateTicketAsync(reverse: false);
        using CancellationTokenSource cancellation = new CancellationTokenSource();
        try
        {
            await store.Data.LookupEntered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Task<CreateReturnTicket_UCOutput> waiting = store.CreateTicketAsync(reverse: true, cancellation.Token);
            await store.WaitForLockAsync();
            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
            store.Data.ReleaseLookup.TrySetResult(true);
            await first.WaitAsync(TimeSpan.FromSeconds(10));
            await using AsyncServiceScope scope = store.Services.CreateAsyncScope();
            IAfterSaleIntakeTransaction transaction = scope.ServiceProvider.GetRequiredService<IAfterSaleIntakeTransaction>();
            await transaction.ExecuteAsync(store.Data.Keys, () => Task.FromResult(true), CancellationToken.None)
                .WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<AfterSaleDbContext>().ReturnTickets.CountAsync());
        }
        finally
        {
            cancellation.Cancel();
            store.Data.ReleaseLookup.TrySetResult(true);
        }
    }

    internal sealed class SerialData : IAfterSaleOrders, IAfterSaleInventory, IReturnOrderPricing
    {
        private int _lookups;
        internal int PriceReads;
        internal bool PauseFirstPrice { get; set; }
        internal TaskCompletionSource<bool> PriceEntered { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource<bool> ReleasePrice { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        internal bool PauseFirstLookup { get; set; }
        internal Guid OrderId { get; } = Guid.NewGuid();
        internal Guid CustomerId { get; } = Guid.NewGuid();
        internal List<AfterSaleSerialKey> Keys { get; } = new List<AfterSaleSerialKey>
        {
            new AfterSaleSerialKey(Guid.NewGuid(), "PG-INTAKE-A"),
            new AfterSaleSerialKey(Guid.NewGuid(), "PG-INTAKE-B")
        };
        internal TaskCompletionSource<bool> LookupEntered { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource<bool> ReleaseLookup { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<List<AfterSaleSale>> GetSerialSalesAsync(string serialNumber, Guid? productId, CancellationToken cancellationToken)
        {
            if (PauseFirstLookup && Interlocked.Increment(ref _lookups) == 1)
            {
                LookupEntered.TrySetResult(true);
                await ReleaseLookup.Task.WaitAsync(cancellationToken);
            }
            return Keys.Where(key => key.SerialNumber == serialNumber && (!productId.HasValue || key.ProductId == productId.Value))
                .Select(key => new AfterSaleSale(OrderId, CustomerId, key.ProductId, key.SerialNumber,
                    "DELIVERED", new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero))).ToList();
        }

        public Task<List<AfterSaleUnit>> GetSerialUnitsAsync(string serialNumber, Guid? productId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(Keys.Where(key => key.SerialNumber == serialNumber && (!productId.HasValue || key.ProductId == productId.Value))
                .Select(key => new AfterSaleUnit(key.ProductId, key.SerialNumber, "SOLD")).ToList());
        }

        public async Task<ReturnOrderPricing?> GetAsync(Guid orderId, CancellationToken cancellationToken)
        {
            int reads = Interlocked.Increment(ref PriceReads);
            if (PauseFirstPrice && reads == 1)
            {
                PriceEntered.TrySetResult(true);
                await ReleasePrice.Task.WaitAsync(cancellationToken);
            }
            return new ReturnOrderPricing(OrderId, CustomerId, "DELIVERED", 200000, 0, 0, 200000, 0,
                Keys.Select(key => new ReturnOrderLinePricing(key.ProductId, 100000, 1, new List<string> { key.SerialNumber })).ToList());
        }
    }

    internal sealed class PostgresStore : IAsyncDisposable
    {
        private readonly string _maintenanceConnection;
        private readonly string _databaseName;
        private readonly string _connection;
        internal ServiceProvider Services { get; }
        internal SerialData Data { get; }
        internal AfterSaleSaveFailureInterceptor SaveFailure { get; }

        private PostgresStore(string maintenanceConnection, string databaseName, string connection,
            ServiceProvider services, SerialData data, AfterSaleSaveFailureInterceptor saveFailure)
        {
            _maintenanceConnection = maintenanceConnection;
            _databaseName = databaseName;
            _connection = connection;
            Services = services;
            Data = data;
            SaveFailure = saveFailure;
        }

        internal static async Task<PostgresStore> CreateAsync()
        {
            NpgsqlConnectionStringBuilder connection = new NpgsqlConnectionStringBuilder(
                Environment.GetEnvironmentVariable(RealContractsPostgresFactAttribute.Variable))
            {
                Pooling = false, Timeout = 5, CommandTimeout = 15
            };
            string maintenance = connection.ConnectionString;
            string name = "aftersale_test_" + Guid.NewGuid().ToString("N");
            await using NpgsqlConnection admin = new NpgsqlConnection(maintenance);
            await admin.OpenAsync();
            await using NpgsqlCommand create = new NpgsqlCommand($"CREATE DATABASE \"{name}\"", admin);
            await create.ExecuteNonQueryAsync();
            connection.Database = name;
            ServiceCollection services = new ServiceCollection();
            services.AddLogging();
            IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AFTERSALE:DbConnectionString"] = connection.ConnectionString
            }).Build();
            AfterSaleRegistration.RegisterModule(services, configuration);
            SerialData data = new SerialData();
            services.AddSingleton<IAfterSaleOrders>(data);
            services.AddSingleton<IAfterSaleInventory>(data);
            services.AddSingleton<IReturnOrderPricing>(data);
            AfterSaleSaveFailureInterceptor saveFailure = new AfterSaleSaveFailureInterceptor();
            services.AddDbContext<AfterSaleDbContext>(options => options.AddInterceptors(saveFailure));
            PostgresStore store = new PostgresStore(maintenance, name, connection.ConnectionString,
                services.BuildServiceProvider(), data, saveFailure);
            try
            {
                await using AsyncServiceScope scope = store.Services.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<AfterSaleDbContext>().Database.EnsureCreatedAsync();
                return store;
            }
            catch
            {
                await store.DisposeAsync();
                throw;
            }
        }

        internal async Task<CreateReturnTicket_UCOutput> CreateTicketAsync(bool reverse, CancellationToken cancellationToken = default)
        {
            await using AsyncServiceScope scope = Services.CreateAsyncScope();
            List<AfterSaleSerialKey> keys = Data.Keys.ToList();
            if (reverse)
            {
                keys.Reverse();
            }
            return await scope.ServiceProvider.GetRequiredService<ISender>().Send(new CreateReturnTicket_UCInput(
                Guid.NewGuid(), "Hàng lỗi", "Người mang hàng", "0901234567", null, keys), cancellationToken);
        }

        internal async Task WaitForLockAsync(bool ticketLock = false)
        {
            await using NpgsqlConnection observer = new NpgsqlConnection(_connection);
            await observer.OpenAsync();
            await using NpgsqlCommand query = new NpgsqlCommand("""
                SELECT EXISTS (SELECT FROM pg_stat_activity WHERE datname = current_database()
                    AND wait_event_type = 'Lock' AND query LIKE @queryPattern)
                """, observer);
            query.Parameters.AddWithValue("queryPattern", ticketLock ? "%ReturnTicket%FOR UPDATE%" : "%pg_advisory_xact_lock%");
            using CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            while (!Equals(await query.ExecuteScalarAsync(timeout.Token), true))
            {
                await Task.Delay(20, timeout.Token);
            }
        }

        public async ValueTask DisposeAsync()
        {
            await Services.DisposeAsync();
            if (!_databaseName.StartsWith("aftersale_test_", StringComparison.Ordinal)
                || _databaseName.Length != "aftersale_test_".Length + 32)
            {
                throw new InvalidOperationException("Refusing to drop an unexpected test database.");
            }
            await using NpgsqlConnection admin = new NpgsqlConnection(_maintenanceConnection);
            await admin.OpenAsync();
            await using NpgsqlCommand drop = new NpgsqlCommand($"DROP DATABASE \"{_databaseName}\" WITH (FORCE)", admin);
            await drop.ExecuteNonQueryAsync();
        }
    }
}

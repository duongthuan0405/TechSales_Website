using AfterSaleModule.Application.Ports;
using AfterSaleModule.Application.Services;
using AfterSaleModule.Application.UseCases.CreateRepairTicket;
using AfterSaleModule.Application.UseCases.CreateReturnTicket;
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

public sealed class RepairReturnIntakeConcurrencyPostgresTests
{
    [RealContractsPostgresFact]
    public async Task Concurrent_return_and_repair_intake_for_same_serial_only_accept_one_ticket()
    {
        await using PostgresStore store = await PostgresStore.CreateAsync();
        store.Serial.PauseFirstLookup = true;
        Task first = store.CreateRepairAsync();
        try
        {
            await store.Serial.LookupEntered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Task second = store.CreateReturnAsync();
            await store.WaitForAdvisoryLockAsync();
            Assert.False(second.IsCompleted);
            store.Serial.ReleaseLookup.TrySetResult(true);
            await first.WaitAsync(TimeSpan.FromSeconds(10));
            DomainException conflict = await Assert.ThrowsAsync<DomainException>(() => second.WaitAsync(TimeSpan.FromSeconds(10)));
            Assert.Contains(conflict.Code, new[]
            {
                DomainExceptionCode.RepairUnitUnavailable,
                DomainExceptionCode.ReturnUnitUnavailable
            });

            await using AsyncServiceScope scope = store.Services.CreateAsyncScope();
            AfterSaleDbContext db = scope.ServiceProvider.GetRequiredService<AfterSaleDbContext>();
            Assert.Equal(1, await db.RepairTickets.CountAsync() + await db.ReturnTickets.CountAsync());
            Assert.Equal(1, await db.RepairTicketItems.CountAsync() + await db.ReturnTicketItems.CountAsync());
        }
        finally
        {
            store.Serial.ReleaseLookup.TrySetResult(true);
        }
    }

    private sealed class SerialFixture : IAfterSaleOrders, IAfterSaleInventory, IReturnOrderPricing
    {
        private int _lookups;
        internal Guid OrderId { get; } = Guid.NewGuid();
        internal Guid CustomerId { get; } = Guid.NewGuid();
        internal Guid ProductId { get; } = Guid.NewGuid();
        internal string SerialNumber { get; } = "RETURN-REPAIR-CONCURRENT-1";
        internal bool PauseFirstLookup { get; set; }
        internal TaskCompletionSource<bool> LookupEntered { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource<bool> ReleaseLookup { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<List<AfterSaleSale>> GetSerialSalesAsync(string serialNumber, Guid? productId, CancellationToken cancellationToken)
        {
            if (PauseFirstLookup && Interlocked.Increment(ref _lookups) == 1)
            {
                LookupEntered.TrySetResult(true);
                await ReleaseLookup.Task.WaitAsync(cancellationToken);
            }
            if (serialNumber != SerialNumber || productId.HasValue && productId.Value != ProductId)
            {
                return new List<AfterSaleSale>();
            }
            return new List<AfterSaleSale>
            {
                new AfterSaleSale(OrderId, CustomerId, ProductId, SerialNumber, "DELIVERED",
                    new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero))
            };
        }

        public Task<List<AfterSaleUnit>> GetSerialUnitsAsync(string serialNumber, Guid? productId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (serialNumber != SerialNumber || productId.HasValue && productId.Value != ProductId)
            {
                return Task.FromResult(new List<AfterSaleUnit>());
            }
            return Task.FromResult(new List<AfterSaleUnit> { new AfterSaleUnit(ProductId, SerialNumber, "SOLD") });
        }

        public Task<ReturnOrderPricing?> GetAsync(Guid orderId, CancellationToken cancellationToken)
        {
            return Task.FromResult<ReturnOrderPricing?>(new ReturnOrderPricing(OrderId, CustomerId, "DELIVERED",
                100000, 0, 0, 100000, 0,
                new List<ReturnOrderLinePricing> { new ReturnOrderLinePricing(ProductId, 100000, 1, new List<string> { SerialNumber }) }));
        }
    }

    private sealed class PostgresStore : IAsyncDisposable
    {
        private readonly string _maintenanceConnection;
        private readonly string _databaseName;
        private readonly string _connection;
        internal ServiceProvider Services { get; }
        internal SerialFixture Serial { get; }

        private PostgresStore(string maintenanceConnection, string databaseName, string connection,
            ServiceProvider services, SerialFixture serial)
        {
            _maintenanceConnection = maintenanceConnection;
            _databaseName = databaseName;
            _connection = connection;
            Services = services;
            Serial = serial;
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
            SerialFixture serial = new SerialFixture();
            services.AddSingleton<IAfterSaleOrders>(serial);
            services.AddSingleton<IAfterSaleInventory>(serial);
            services.AddSingleton<IReturnOrderPricing>(serial);
            ServiceProvider provider = services.BuildServiceProvider();
            PostgresStore store = new PostgresStore(maintenance, name, connection.ConnectionString, provider, serial);
            try
            {
                await using AsyncServiceScope scope = provider.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<AfterSaleDbContext>().Database.EnsureCreatedAsync();
                return store;
            }
            catch
            {
                await store.DisposeAsync();
                throw;
            }
        }

        internal async Task CreateRepairAsync()
        {
            await using AsyncServiceScope scope = Services.CreateAsyncScope();
            CreateRepairTicket_UCInput input = new CreateRepairTicket_UCInput(Guid.NewGuid(), "Người mang máy",
                "0901234567", null, null, new List<CreateRepairTicketItemInput?>
                {
                    new CreateRepairTicketItemInput(Serial.ProductId, Serial.SerialNumber, "Không lên nguồn", "Đã nhận")
                });
            await scope.ServiceProvider.GetRequiredService<ISender>().Send(input);
        }

        internal async Task CreateReturnAsync()
        {
            await using AsyncServiceScope scope = Services.CreateAsyncScope();
            CreateReturnTicket_UCInput input = new CreateReturnTicket_UCInput(Guid.NewGuid(), "Hàng lỗi",
                "Người mang hàng", "0901234567", null,
                new List<AfterSaleSerialKey> { new AfterSaleSerialKey(Serial.ProductId, Serial.SerialNumber) });
            await scope.ServiceProvider.GetRequiredService<ISender>().Send(input);
        }

        internal async Task WaitForAdvisoryLockAsync()
        {
            await using NpgsqlConnection observer = new NpgsqlConnection(_connection);
            await observer.OpenAsync();
            await using NpgsqlCommand query = new NpgsqlCommand("""
                SELECT EXISTS (SELECT FROM pg_stat_activity WHERE datname = current_database()
                    AND wait_event_type = 'Lock' AND query LIKE '%pg_advisory_xact_lock%')
                """, observer);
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

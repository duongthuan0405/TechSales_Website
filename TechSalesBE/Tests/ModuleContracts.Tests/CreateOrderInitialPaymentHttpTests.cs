using System.Net;
using System.Text.Json;
using AfterSaleModule.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrderingModule.Application.Ports;
using PaymentRefundModule.Application.Services;
using PaymentRefundModule.Domain.Enums;
using PaymentRefundModule.Infrastructure.Persistence;
using PaymentRefundModule.Infrastructure.Persistence.Models;
using PaymentRefundModule.Presentation.Contracts.CreatePayment;
using TechSalesBE.WebAPI.Integration;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class CreateOrderInitialPaymentHttpTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Create_order_persists_exactly_one_real_initial_payment_without_gateway_url(bool online)
    {
        await using SqliteConnection paymentConnection = new SqliteConnection("Data Source=:memory:");
        await paymentConnection.OpenAsync();
        await SeedMethodsAsync(paymentConnection);
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync(
            services => ConfigureRealPayment(services, paymentConnection));
        Guid methodId = online ? OrderingCheckoutMockData.OnlineMethodId : OrderingCheckoutMockData.CashMethodId;
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, "/api/orders",
            OrderingCheckoutMockData.CustomerId, Request(methodId));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement data = json.RootElement.GetProperty("data");
        Guid orderId = data.GetProperty("orderId").GetGuid();
        Guid paymentId = data.GetProperty("paymentId").GetGuid();
        Assert.True(data.GetProperty("paymentInitialized").GetBoolean());
        Assert.Equal(JsonValueKind.Null, data.GetProperty("paymentWarning").ValueKind);

        await using PaymentRefundDbContext db = new PaymentRefundDbContext(PaymentOptions(paymentConnection));
        PaymentDbModel payment = Assert.Single(await db.Payments.AsNoTracking().ToListAsync());
        Assert.Equal(paymentId, payment.Id);
        Assert.Equal(orderId, payment.OrderId);
        Assert.Equal(PaymentType.ORDER, payment.Type);
        Assert.Equal(TransactionStatus.PENDING, payment.Status);
        Assert.Equal(methodId, payment.TransactionMethodId);
        Assert.Equal(data.GetProperty("totalAmount").GetInt64(), payment.Amount);
        Assert.Null(payment.PaymentUrl);
        Assert.Null(payment.TransactionRef);
        Guid actualOwner = await app.WithDatabaseAsync(async orderDb =>
            (await orderDb.Orders.SingleAsync(order => order.Id == orderId)).UserId);
        Assert.Equal(OrderingCheckoutMockData.CustomerId, actualOwner);
    }

    [Fact]
    public async Task Missing_method_is_rejected_before_order_or_inventory_changes()
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync();
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, "/api/orders",
            OrderingCheckoutMockData.CustomerId, new
            {
                items = new[] { new { productId = OrderingCheckoutMockData.ProductId, quantity = 1 } },
                addressId = OrderingCheckoutMockData.AddressId
            });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, app.Mocks.ReserveCalls);
        Assert.Equal(0, await app.WithDatabaseAsync(db => db.Orders.CountAsync()));
    }

    [Fact]
    public async Task Lost_payment_response_keeps_both_committed_order_and_payment_without_retrying_creation()
    {
        await using SqliteConnection paymentConnection = new SqliteConnection("Data Source=:memory:");
        await paymentConnection.OpenAsync();
        await SeedMethodsAsync(paymentConnection);
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync(services =>
        {
            ConfigureRealPayment(services, paymentConnection);
            services.AddScoped<IOrderingPaymentCreation, LostPaymentResponse>();
        });
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, "/api/orders",
            OrderingCheckoutMockData.CustomerId, Request(OrderingCheckoutMockData.OnlineMethodId));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement data = json.RootElement.GetProperty("data");
        Assert.False(data.GetProperty("paymentInitialized").GetBoolean());
        Assert.Equal(JsonValueKind.Null, data.GetProperty("paymentId").ValueKind);
        await using PaymentRefundDbContext db = new PaymentRefundDbContext(PaymentOptions(paymentConnection));
        PaymentDbModel payment = Assert.Single(await db.Payments.AsNoTracking().ToListAsync());
        Assert.Equal(data.GetProperty("orderId").GetGuid(), payment.OrderId);
        Assert.Equal(TransactionStatus.PENDING, payment.Status);
        Assert.Equal(1, await app.WithDatabaseAsync(orderDb => orderDb.Orders.CountAsync()));
        Assert.Equal(0, app.Mocks.ReleaseCalls);
    }

    [Fact]
    public async Task Invalid_method_fails_real_payment_preflight_before_order_is_committed()
    {
        await using SqliteConnection paymentConnection = new SqliteConnection("Data Source=:memory:");
        await paymentConnection.OpenAsync();
        await SeedMethodsAsync(paymentConnection);
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync(
            services => ConfigureRealPayment(services, paymentConnection));
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, "/api/orders",
            OrderingCheckoutMockData.CustomerId, Request(Guid.NewGuid()));
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(0, app.Mocks.ReserveCalls);
        Assert.Equal(0, await app.WithDatabaseAsync(db => db.Orders.CountAsync()));
        await using PaymentRefundDbContext db = new PaymentRefundDbContext(PaymentOptions(paymentConnection));
        Assert.Empty(await db.Payments.ToListAsync());
    }

    [Fact]
    public async Task Payment_failure_returns_created_order_with_payment_warning_and_keeps_reserved_stock()
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync();
        app.Mocks.FailPaymentCreate = true;
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, "/api/orders",
            OrderingCheckoutMockData.CustomerId, Request(OrderingCheckoutMockData.CashMethodId));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement data = json.RootElement.GetProperty("data");
        Assert.False(data.GetProperty("paymentInitialized").GetBoolean());
        Assert.Equal(JsonValueKind.Null, data.GetProperty("paymentId").ValueKind);
        Assert.False(string.IsNullOrWhiteSpace(data.GetProperty("paymentWarning").GetString()));
        Assert.Equal(1, await app.WithDatabaseAsync(db => db.Orders.CountAsync()));
        Assert.True(app.Mocks.Reservations.ContainsKey(data.GetProperty("orderId").GetGuid()));
        Assert.Equal(0, app.Mocks.ReleaseCalls);
    }

    private static object Request(Guid methodId)
    {
        return new
        {
            items = new[] { new { productId = OrderingCheckoutMockData.ProductId, quantity = 2 } },
            addressId = OrderingCheckoutMockData.AddressId,
            transactionMethodId = methodId,
            voucherCode = "SAVE10",
            customerId = OrderingCheckoutMockData.OtherCustomerId // Client identity must not override the token.
        };
    }

    private static DbContextOptions<PaymentRefundDbContext> PaymentOptions(SqliteConnection connection)
    {
        return new DbContextOptionsBuilder<PaymentRefundDbContext>().UseSqlite(connection)
            .ReplaceService<IModelCustomizer, PaymentSqliteModelCustomizer>().Options;
    }

    private static async Task SeedMethodsAsync(SqliteConnection connection)
    {
        await using PaymentRefundDbContext db = new PaymentRefundDbContext(PaymentOptions(connection));
        await db.Database.EnsureCreatedAsync();
        db.TransactionMethods.AddRange(
            new TransactionMethodDbModel { Id = OrderingCheckoutMockData.CashMethodId, Name = "Cash", Code = "CASH", Type = TransactionMethodType.CASH },
            new TransactionMethodDbModel { Id = OrderingCheckoutMockData.OnlineMethodId, Name = "VNPay", Code = "VNPAY", Type = TransactionMethodType.ONLINE });
        await db.SaveChangesAsync();
    }

    private static void ConfigureRealPayment(IServiceCollection services, SqliteConnection connection)
    {
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["PAYMENTREFUND:DbConnectionString"] = "Host=unused;Database=unused"
        }).Build();
        PaymentRefundModule.Presentation.ModuleRegistration.ModuleRegistration.RegisterModule(services, configuration);
        services.RemoveAll<DbContextOptions<PaymentRefundDbContext>>();
        services.RemoveAll<IDbContextOptionsConfiguration<PaymentRefundDbContext>>();
        services.AddDbContext<PaymentRefundDbContext>(options => options.UseSqlite(connection)
            .ReplaceService<IModelCustomizer, PaymentSqliteModelCustomizer>());
        services.AddScoped<IPaymentLockService, SqlitePaymentLock>();
        services.AddScoped<IOrderingPaymentCreation, OrderingPaymentCreationAdapter>();
        services.AddSingleton<IRepairPaymentQuery, UnusedRepairQuery>();
    }

    private sealed class SqlitePaymentLock : IPaymentLockService
    {
        private readonly PaymentRefundDbContext _db;

        public SqlitePaymentLock(PaymentRefundDbContext db)
        {
            _db = db;
        }

        public Task LockReferenceAsync(PaymentType type, Guid refId, CancellationToken cancellationToken = default)
        {
            Assert.NotNull(_db.Database.CurrentTransaction);
            return Task.CompletedTask;
        }

        public Task<bool> TryLockReferenceAsync(PaymentType type, Guid refId, CancellationToken cancellationToken = default)
        {
            Assert.NotNull(_db.Database.CurrentTransaction);
            return Task.FromResult(true);
        }
    }

    private sealed class UnusedRepairQuery : IRepairPaymentQuery
    {
        public Task<RepairPaymentSnapshot?> GetAsync(Guid repairId, CancellationToken cancellationToken = default)
        {
            throw new InvalidOperationException("An ORDER payment must not query AfterSale.");
        }
    }

    private sealed class LostPaymentResponse : IOrderingPaymentCreation
    {
        private readonly OrderingPaymentCreationAdapter _adapter;

        public LostPaymentResponse(IPaymentCreateContract contract)
        {
            _adapter = new OrderingPaymentCreationAdapter(contract);
        }

        public Task EnsureMethodAvailableAsync(Guid transactionMethodId, CancellationToken cancellationToken = default)
        {
            return _adapter.EnsureMethodAvailableAsync(transactionMethodId, cancellationToken);
        }

        public async Task<Guid> CreateAsync(Guid customerId, Guid orderId, Guid transactionMethodId,
            CancellationToken cancellationToken = default)
        {
            await _adapter.CreateAsync(customerId, orderId, transactionMethodId, cancellationToken);
            throw new IOException("Test response lost after Payment committed.");
        }
    }

    private sealed class PaymentSqliteModelCustomizer : ModelCustomizer
    {
        public PaymentSqliteModelCustomizer(ModelCustomizerDependencies dependencies) : base(dependencies) { }

        public override void Customize(ModelBuilder modelBuilder, DbContext context)
        {
            base.Customize(modelBuilder, context);
            modelBuilder.Entity<PaymentDbModel>().Property(payment => payment.CreatedAt)
                .HasConversion(value => value.UtcTicks, value => new DateTimeOffset(value, TimeSpan.Zero)).HasColumnType("INTEGER");
        }
    }
}

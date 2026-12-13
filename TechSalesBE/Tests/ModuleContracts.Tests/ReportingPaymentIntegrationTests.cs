using System.Net;
using System.Text.Json;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Infrastructure.Persistence;
using AfterSaleModule.Infrastructure.Persistence.Models;
using CatalogModule.Contracts;
using CommonModule.Presentation.Middlewares;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using OrderingModule.Contracts;
using OrderingModule.Domain.Enums;
using OrderingModule.Infrastructure.Persistence;
using OrderingModule.Infrastructure.Services;
using PaymentRefundModule.Domain.Enums;
using PaymentRefundModule.Infrastructure.Persistence;
using PaymentRefundModule.Infrastructure.Persistence.Models;
using PromotionModule.Infrastructure.Persistence;
using PromotionModule.Infrastructure.Persistence.Models;
using TechSalesBE.WebAPI.Integration;
using Xunit;
using CommonRegistration = CommonModule.Presentation.ModuleRegistration.ModuleRegistration;
using ReportingRegistration = ReportingModule.Presentation.ModuleRegistration.ModuleRegistration;

namespace ModuleContracts.Tests;

public sealed class ReportingPaymentIntegrationTests
{
    private static readonly DateTimeOffset Start = new DateTimeOffset(2026, 11, 30, 17, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset End = Start.AddDays(31);

    [Fact]
    public async Task Cash_flow_selects_actual_successful_rows_at_the_vietnamese_date_boundaries()
    {
        await using SqliteConnection connection = await OpenDatabaseAsync();
        await using PaymentRefundDbContext db = await CreatePaymentDatabaseAsync(connection);
        Guid orderId = Guid.NewGuid();
        Guid methodId = await AddPaymentMethodAsync(db);
        db.Payments.AddRange(
            Payment(orderId, methodId, 200_000, Start),
            Payment(orderId, methodId, 300_000, End.AddTicks(-1)),
            Payment(orderId, methodId, 900_000, End),
            Payment(orderId, methodId, 800_000, Start.AddTicks(-1)),
            Payment(orderId, methodId, 700_000, Start, TransactionStatus.PENDING));
        db.Refunds.AddRange(
            Refund(orderId, 100_000, Start.AddDays(-1), Start),
            Refund(orderId, 900_000, Start, null, TransactionStatus.PENDING),
            Refund(orderId, 900_000, Start, End));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        JsonElement body = await ReadAsync("cash-flow", HttpStatusCode.OK,
            services => services.AddSingleton(db));
        JsonElement data = body.GetProperty("data");

        Assert.Equal(500_000L, data.GetProperty("orderCollectedAmount").GetInt64());
        Assert.Equal(100_000L, data.GetProperty("cancellationRefundAmount").GetInt64());
        Assert.Equal(400_000L, data.GetProperty("netCollectedAmount").GetInt64());
        Assert.Equal(2, data.GetProperty("successfulPaymentCount").GetInt32());
        Assert.Equal(1, data.GetProperty("successfulRefundCount").GetInt32());
        Assert.Empty(db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Cash_flow_reports_a_successful_payment_without_completed_at_as_invalid_data()
    {
        await using SqliteConnection connection = await OpenDatabaseAsync();
        await using PaymentRefundDbContext db = await CreatePaymentDatabaseAsync(connection);
        db.Payments.Add(Payment(Guid.NewGuid(), await AddPaymentMethodAsync(db), 50_000, null));
        await db.SaveChangesAsync();

        JsonElement body = await ReadAsync("cash-flow", HttpStatusCode.InternalServerError,
            services => services.AddSingleton(db));

        Assert.Equal("REPORTING_CASH_FLOW_INVALID_SOURCE_DATA", body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Orders_reads_the_settled_amount_even_when_success_was_outside_the_order_period()
    {
        await using OrderSqliteStore orders = await OrderSqliteStore.CreateAsync();
        Guid customer = Guid.NewGuid();
        Guid paidId = await orders.AddOrderAsync(customer, OrderStatus.DELIVERED, Start);
        Guid partialId = await orders.AddOrderAsync(customer, OrderStatus.DELIVERED, Start);
        await using SqliteConnection connection = await OpenDatabaseAsync();
        await using PaymentRefundDbContext db = await CreatePaymentDatabaseAsync(connection);
        Guid methodId = await AddPaymentMethodAsync(db);
        db.Payments.AddRange(Payment(paidId, methodId, 210_000, End.AddDays(1)),
            Payment(partialId, methodId, 100_000, Start),
            Payment(partialId, methodId, 110_000, Start),
            Payment(partialId, methodId, 210_000, Start, TransactionStatus.FAILED));
        await db.SaveChangesAsync();

        JsonElement body = await ReadAsync("orders", HttpStatusCode.OK, services =>
        {
            services.AddSingleton<OrderingDbContext>(orders.Db);
            services.AddSingleton(db);
        });
        JsonElement data = body.GetProperty("data");

        Assert.Equal(2, data.GetProperty("totalOrders").GetInt32());
        Assert.Equal(1, data.GetProperty("deliveredAndPaidOrderCount").GetInt32());
    }

    [Fact]
    public async Task Refunds_reads_cancellations_across_order_and_refund_periods()
    {
        await using OrderSqliteStore orders = await OrderSqliteStore.CreateAsync();
        Guid orderId = await orders.AddOrderAsync(Guid.NewGuid(), OrderStatus.CANCELLED, Start.AddDays(-1));
        await using SqliteConnection paymentConnection = await OpenDatabaseAsync();
        await using PaymentRefundDbContext db = await CreatePaymentDatabaseAsync(paymentConnection);
        db.Refunds.AddRange(Refund(orderId, 100_000, Start.AddDays(-1), Start),
            Refund(orderId, 40_000, Start, null, TransactionStatus.PENDING),
            Refund(orderId, 90_000, End, null, TransactionStatus.PENDING));
        await db.SaveChangesAsync();
        await using SqliteConnection afterSaleConnection = await OpenDatabaseAsync();
        await using AfterSaleDbContext afterSale = new AfterSaleDbContext(
            new DbContextOptionsBuilder<AfterSaleDbContext>().UseSqlite(afterSaleConnection).Options);
        await afterSale.Database.EnsureCreatedAsync();

        JsonElement body = await ReadAsync("refunds", HttpStatusCode.OK, services =>
        {
            services.AddSingleton<OrderingDbContext>(orders.Db);
            services.AddSingleton(db);
            services.AddSingleton(afterSale);
        });
        JsonElement data = body.GetProperty("data");

        Assert.Equal(100_000L, data.GetProperty("totalSuccessfulRefundAmount").GetInt64());
        Assert.Equal(40_000L, data.GetProperty("pendingRefundAmount").GetInt64());
        Assert.Equal(0L, data.GetProperty("recognizedRevenueRefundAmount").GetInt64());
    }

    [Fact]
    public async Task Refunds_rejects_a_return_ticket_linked_to_a_different_order()
    {
        await using OrderSqliteStore orders = await OrderSqliteStore.CreateAsync();
        Guid customer = Guid.NewGuid();
        Guid orderId = await orders.AddOrderAsync(customer, OrderStatus.DELIVERED, Start);
        Guid otherOrderId = await orders.AddOrderAsync(customer, OrderStatus.DELIVERED, Start);
        await using SqliteConnection paymentConnection = await OpenDatabaseAsync();
        await using PaymentRefundDbContext db = await CreatePaymentDatabaseAsync(paymentConnection);
        await using SqliteConnection afterSaleConnection = await OpenDatabaseAsync();
        await using AfterSaleDbContext afterSale = new AfterSaleDbContext(
            new DbContextOptionsBuilder<AfterSaleDbContext>().UseSqlite(afterSaleConnection).Options);
        await afterSale.Database.EnsureCreatedAsync();

        ReturnTicketDbModel ticket = new ReturnTicketDbModel
        {
            Id = Guid.NewGuid(), OrderId = otherOrderId, CustomerId = customer, CreatedBy = customer,
            ContactName = "Khách thử nghiệm", ContactPhone = "0900000000", ReasonDescription = "Trả hàng",
            CreatedAt = Start, UpdatedAt = Start
        };
        afterSale.ReturnTickets.Add(ticket);
        await afterSale.SaveChangesAsync();
        RefundDbModel refund = Refund(orderId, 50_000, Start, null, TransactionStatus.PENDING);
        refund.Type = RefundType.ORDER_RETURN;
        refund.ReturnTicketId = ticket.Id;
        db.Refunds.Add(refund);
        await db.SaveChangesAsync();

        JsonElement result = await ReadAsync("refunds", HttpStatusCode.InternalServerError, services =>
        {
            services.AddSingleton<OrderingDbContext>(orders.Db);
            services.AddSingleton(db);
            services.AddSingleton(afterSale);
        });
        Assert.Equal("REPORTING_REVENUE_INVALID_SOURCE_DATA", result.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Revenue_endpoints_read_repair_payment_and_all_machines_from_the_registered_sources()
    {
        await using OrderSqliteStore orders = await OrderSqliteStore.CreateAsync();
        await using SqliteConnection paymentConnection = await OpenDatabaseAsync();
        await using PaymentRefundDbContext db = await CreatePaymentDatabaseAsync(paymentConnection);
        await using SqliteConnection afterSaleConnection = await OpenDatabaseAsync();
        await using AfterSaleDbContext afterSale = new AfterSaleDbContext(
            new DbContextOptionsBuilder<AfterSaleDbContext>().UseSqlite(afterSaleConnection)
                .ReplaceService<IModelCustomizer, AfterSaleDbModelTests.ReportingSqliteModelCustomizer>().Options);
        await afterSale.Database.EnsureCreatedAsync();

        var ticket = AfterSaleDbModelTests.NewRepairTicket(Guid.NewGuid());
        var item = AfterSaleDbModelTests.NewRepairItem(ticket.Id, "REPORT-REAL-REPAIR", 300_000);
        item.Status = RepairTicketItemStatus.COMPLETED;
        item.DeliveredToCustomerAt = Start.AddDays(1);
        ticket.Items.Add(item);
        afterSale.RepairTickets.Add(ticket);
        await afterSale.SaveChangesAsync();

        PaymentDbModel payment = Payment(Guid.NewGuid(), await AddPaymentMethodAsync(db), 300_000, Start.AddDays(-1));
        payment.Type = PaymentType.REPAIR;
        payment.OrderId = null;
        payment.RepairRequestId = ticket.Id;
        db.Payments.Add(payment);
        await db.SaveChangesAsync();
        Action<IServiceCollection> configure = services =>
        {
            services.AddSingleton<OrderingDbContext>(orders.Db);
            services.AddSingleton(db);
            services.AddSingleton(afterSale);
        };

        JsonElement overview = (await ReadAsync("overview", HttpStatusCode.OK, configure)).GetProperty("data");
        JsonElement trend = (await ReadAsync("revenue-trend", HttpStatusCode.OK, configure)).GetProperty("data");

        Assert.Equal(300_000L, overview.GetProperty("repairRevenue").GetInt64());
        Assert.Equal(0L, overview.GetProperty("salesRevenue").GetInt64());
        Assert.Equal(300_000L, trend[1].GetProperty("repairRevenue").GetInt64());
        Assert.Equal(300_000L, trend.EnumerateArray().Sum(row => row.GetProperty("grossRevenue").GetInt64()));
    }

    [Theory]
    [InlineData("overview")]
    [InlineData("revenue-trend")]
    public async Task Revenue_endpoints_report_missing_repair_ticket_for_a_successful_payment(string endpoint)
    {
        await using OrderSqliteStore orders = await OrderSqliteStore.CreateAsync();
        await using SqliteConnection paymentConnection = await OpenDatabaseAsync();
        await using PaymentRefundDbContext db = await CreatePaymentDatabaseAsync(paymentConnection);
        await using SqliteConnection afterSaleConnection = await OpenDatabaseAsync();
        await using AfterSaleDbContext afterSale = new AfterSaleDbContext(
            new DbContextOptionsBuilder<AfterSaleDbContext>().UseSqlite(afterSaleConnection)
                .ReplaceService<IModelCustomizer, AfterSaleDbModelTests.ReportingSqliteModelCustomizer>().Options);
        await afterSale.Database.EnsureCreatedAsync();
        PaymentDbModel payment = Payment(Guid.NewGuid(), await AddPaymentMethodAsync(db), 300_000, Start);
        payment.Type = PaymentType.REPAIR;
        payment.OrderId = null;
        payment.RepairRequestId = Guid.NewGuid();
        db.Payments.Add(payment);
        await db.SaveChangesAsync();

        JsonElement result = await ReadAsync(endpoint, HttpStatusCode.InternalServerError, services =>
        {
            services.AddSingleton<OrderingDbContext>(orders.Db);
            services.AddSingleton(db);
            services.AddSingleton(afterSale);
        });

        Assert.Equal("REPORTING_REVENUE_INVALID_SOURCE_DATA", result.GetProperty("code").GetString());
        Assert.Contains("phiếu sửa chữa", result.GetProperty("message").GetString());
    }

    [Theory]
    [InlineData("top-products")]
    [InlineData("category-sales")]
    [InlineData("brand-sales")]
    public async Task Goods_reports_apply_the_recorded_voucher_to_goods_and_exclude_shipping(string endpoint)
    {
        await using OrderSqliteStore orders = await OrderSqliteStore.CreateAsync();
        await using SqliteConnection connection = await OpenDatabaseAsync();
        await using PaymentRefundDbContext db = await CreatePaymentDatabaseAsync(connection);
        await using SqliteConnection promotionConnection = await OpenDatabaseAsync();
        await using PromotionDbContext promotion = new PromotionDbContext(
            new DbContextOptionsBuilder<PromotionDbContext>().UseSqlite(promotionConnection).Options);
        await promotion.Database.EnsureCreatedAsync();
        IOrderReportingQuery? orderingWithDelivery = null;
        Action<IServiceCollection> configure = services =>
        {
            services.AddSingleton<OrderingDbContext>(orders.Db);
            services.AddSingleton(db);
            services.AddSingleton(promotion);
            if (orderingWithDelivery != null)
            {
                services.AddSingleton<IOrderReportingQuery>(orderingWithDelivery);
            }
            services.AddSingleton<IProductCatalog>(new GetTopSellingProductsHttpTests.CatalogTestSource([]));
        };

        JsonElement empty = (await ReadAsync(endpoint, HttpStatusCode.OK, configure)).GetProperty("data");
        Assert.Equal(0, empty.GetArrayLength());
        Guid orderId = await orders.AddOrderAsync(Guid.NewGuid(), OrderStatus.DELIVERED, Start);
        db.Payments.Add(Payment(orderId, await AddPaymentMethodAsync(db), 210_000, Start));
        await db.SaveChangesAsync();

        JsonElement invalid = await ReadAsync(endpoint, HttpStatusCode.InternalServerError, configure);
        Assert.Equal("REPORTING_REVENUE_INVALID_SOURCE_DATA", invalid.GetProperty("code").GetString());
        Assert.Contains("ngày giao hàng", invalid.GetProperty("message").GetString());

        orderingWithDelivery = new OrderingWithDelivery(new OrderReportingQuery(orders.Db), orderId, Start);
        JsonElement missingVoucher = await ReadAsync(endpoint, HttpStatusCode.InternalServerError, configure);
        Assert.Contains("giảm giá riêng", missingVoucher.GetProperty("message").GetString());

        promotion.OrderVouchers.Add(new OrderVoucherDbModel
        {
            CustomerId = Guid.NewGuid(), OrderId = orderId, VoucherId = Guid.NewGuid(),
            ProductAmount = 200_000, DiscountAmount = 10_000
        });
        await promotion.SaveChangesAsync();

        JsonElement sales = (await ReadAsync(endpoint, HttpStatusCode.OK, configure)).GetProperty("data");
        JsonElement product = Assert.Single(sales.EnumerateArray());
        Assert.Equal(2, product.GetProperty("quantitySold").GetInt32());
        Assert.Equal(190_000L, product.GetProperty("goodsSalesBeforeRefund").GetInt64());
    }

    private sealed class OrderingWithDelivery : IOrderReportingQuery
    {
        private readonly IOrderReportingQuery _source;
        private readonly Guid _orderId;
        private readonly DateTimeOffset _deliveredAt;

        internal OrderingWithDelivery(IOrderReportingQuery source, Guid orderId, DateTimeOffset deliveredAt)
        {
            _source = source;
            _orderId = orderId;
            _deliveredAt = deliveredAt;
        }

        public Task<List<OrderReportingRow>> GetCreatedInPeriodAsync(DateTimeOffset fromInclusive,
            DateTimeOffset toExclusive, CancellationToken cancellationToken)
        {
            return _source.GetCreatedInPeriodAsync(fromInclusive, toExclusive, cancellationToken);
        }

        public Task<List<OrderReportingRow>> GetByIdsAsync(List<Guid> orderIds, CancellationToken cancellationToken)
        {
            return _source.GetByIdsAsync(orderIds, cancellationToken);
        }

        public async Task<List<OrderReportingRow>> GetDeliveredCreatedBeforeAsync(DateTimeOffset toExclusive,
            CancellationToken cancellationToken)
        {
            List<OrderReportingRow> orders = await _source.GetDeliveredCreatedBeforeAsync(toExclusive, cancellationToken);
            return orders.Select(order => order.Id == _orderId ? order with { DeliveredAt = _deliveredAt } : order).ToList();
        }

        public Task<List<OrderReportingGoods>> GetGoodsByOrderIdsAsync(List<Guid> orderIds,
            CancellationToken cancellationToken)
        {
            return _source.GetGoodsByOrderIdsAsync(orderIds, cancellationToken);
        }
    }

    private static async Task<JsonElement> ReadAsync(string endpoint, HttpStatusCode expectedStatus,
        Action<IServiceCollection> configure)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = "Testing"
        });
        builder.WebHost.UseTestServer();
        CommonRegistration.RegisterModule(builder.Services, builder.Configuration);
        ReportingRegistration.RegisterModule(builder.Services, builder.Configuration);
        IntegrationRegistration.RegisterModule(builder.Services, builder.Environment);
        configure(builder.Services);
        builder.Services.AddAuthentication("ReportingTest")
            .AddScheme<AuthenticationSchemeOptions, OrderingTestAuthenticationHandler>("ReportingTest", _ => { });
        builder.Services.AddAuthorization();

        await using WebApplication app = builder.Build();
        app.UseMiddleware<GlobalExceptionMiddleware>();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();

        using HttpClient client = app.GetTestClient();
        using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get,
            $"/api/admin/reports/{endpoint}?FromDate=2026-12-01&ToDate=2026-12-31");
        request.Headers.Add("X-Test-Actor", Guid.NewGuid().ToString());
        request.Headers.Add("X-Test-Role", "Staff");
        using HttpResponseMessage response = await client.SendAsync(request);
        string body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expectedStatus, $"Expected {expectedStatus}, got {response.StatusCode}. {body}");
        using JsonDocument json = JsonDocument.Parse(body);
        return json.RootElement.Clone();
    }

    private static async Task<SqliteConnection> OpenDatabaseAsync()
    {
        SqliteConnection connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        return connection;
    }

    private static async Task<PaymentRefundDbContext> CreatePaymentDatabaseAsync(SqliteConnection connection)
    {
        var options = new DbContextOptionsBuilder<PaymentRefundDbContext>().UseSqlite(connection)
            .ReplaceService<IModelCustomizer, PaymentReportingTimeCustomizer>().Options;
        PaymentRefundDbContext db = new PaymentRefundDbContext(options);
        await db.Database.EnsureCreatedAsync();
        return db;
    }

    private static async Task<Guid> AddPaymentMethodAsync(PaymentRefundDbContext db)
    {
        Guid id = Guid.NewGuid();
        db.TransactionMethods.Add(new TransactionMethodDbModel
        {
            Id = id, Name = "Tiền mặt", Code = "CASH", Type = TransactionMethodType.CASH
        });
        await db.SaveChangesAsync();
        return id;
    }

    private static PaymentDbModel Payment(Guid orderId, Guid methodId, long amount, DateTimeOffset? completedAt,
        TransactionStatus status = TransactionStatus.SUCCESS)
    {
        return new PaymentDbModel
        {
            Id = Guid.NewGuid(), OrderId = orderId, Type = PaymentType.ORDER, TransactionMethodId = methodId,
            Amount = amount, Status = status, CompletedAt = completedAt, CreatedAt = Start.AddDays(-2), UpdatedAt = Start
        };
    }

    private static RefundDbModel Refund(Guid orderId, long amount, DateTimeOffset createdAt, DateTimeOffset? completedAt,
        TransactionStatus status = TransactionStatus.SUCCESS)
    {
        return new RefundDbModel
        {
            Id = Guid.NewGuid(), OrderId = orderId, Type = RefundType.ORDER_CANCELATION, Amount = amount,
            Status = status, CompletedAt = completedAt, CreatedAt = createdAt, UpdatedAt = completedAt ?? createdAt
        };
    }

    private sealed class PaymentReportingTimeCustomizer : ModelCustomizer
    {
        public PaymentReportingTimeCustomizer(ModelCustomizerDependencies dependencies) : base(dependencies)
        {
        }

        public override void Customize(ModelBuilder modelBuilder, DbContext context)
        {
            base.Customize(modelBuilder, context);
            modelBuilder.Entity<PaymentDbModel>().Property(row => row.CompletedAt)
                .HasConversion(value => value.HasValue ? value.Value.UtcTicks : (long?)null,
                    value => value.HasValue ? new DateTimeOffset(value.Value, TimeSpan.Zero) : (DateTimeOffset?)null)
                .HasColumnType("INTEGER");
            modelBuilder.Entity<RefundDbModel>().Property(row => row.CompletedAt)
                .HasConversion(value => value.HasValue ? value.Value.UtcTicks : (long?)null,
                    value => value.HasValue ? new DateTimeOffset(value.Value, TimeSpan.Zero) : (DateTimeOffset?)null)
                .HasColumnType("INTEGER");
            modelBuilder.Entity<RefundDbModel>().Property(row => row.CreatedAt)
                .HasConversion(value => value.UtcTicks, value => new DateTimeOffset(value, TimeSpan.Zero))
                .HasColumnType("INTEGER").HasDefaultValueSql(null);
        }
    }
}

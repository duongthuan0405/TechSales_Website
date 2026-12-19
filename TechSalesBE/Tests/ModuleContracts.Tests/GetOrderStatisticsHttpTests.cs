using System.Net;
using System.Text.Json;
using CommonModule.Presentation.Middlewares;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrderingModule.Contracts;
using OrderingModule.Domain.Enums;
using OrderingModule.Infrastructure.Persistence;
using OrderingModule.Infrastructure.Services;
using ReportingModule.Application.Ports;
using ReportingModule.Application.Exceptions;
using ReportingModule.Domain.ValueObjects;
using TechSalesBE.WebAPI.Integration;
using Xunit;
using CommonRegistration = CommonModule.Presentation.ModuleRegistration.ModuleRegistration;
using ReportingRegistration = ReportingModule.Presentation.ModuleRegistration.ModuleRegistration;

namespace ModuleContracts.Tests;

public sealed class GetOrderStatisticsHttpTests
{
    private const string Route = "/api/admin/reports/orders";
    private const string December = "?FromDate=2026-12-01&ToDate=2026-12-31";

    [Fact]
    public async Task Groups_current_statuses_and_matches_only_a_full_successful_payment_per_delivered_order()
    {
        DateTimeOffset start = new DateTimeOffset(2026, 11, 30, 17, 0, 0, TimeSpan.Zero);
        DateTimeOffset end = start.AddDays(31);
        Guid paid = Guid.NewGuid();
        Guid underpaid = Guid.NewGuid();
        StatisticsOrder approved = new StatisticsOrder(Guid.NewGuid(), ReportOrderStatus.APPROVED, 300_000, start);
        OrderStatisticsTestSource source = new OrderStatisticsTestSource(
            [
                approved, approved,
                new StatisticsOrder(Guid.NewGuid(), ReportOrderStatus.PENDING, 200_000, start),
                new StatisticsOrder(paid, ReportOrderStatus.DELIVERED, 500_000, end.AddTicks(-1)),
                new StatisticsOrder(underpaid, ReportOrderStatus.DELIVERED, 500_000, start),
                new StatisticsOrder(Guid.NewGuid(), ReportOrderStatus.CANCELLED, 900_000, start),
                new StatisticsOrder(Guid.NewGuid(), ReportOrderStatus.SHIPPING, 900_000, end),
                new StatisticsOrder(Guid.NewGuid(), ReportOrderStatus.SHIPPING, 900_000, start.AddTicks(-1))
            ],
            [
                new SuccessfulOrderPayment(paid, 499_000), new SuccessfulOrderPayment(paid, 500_000),
                new SuccessfulOrderPayment(paid, 500_000), new SuccessfulOrderPayment(underpaid, 200_000),
                new SuccessfulOrderPayment(underpaid, 300_000)
            ]);

        JsonElement result = await GetAsync(source, December, HttpStatusCode.OK);
        JsonElement data = result.GetProperty("data");
        Dictionary<string, int> byStatus = data.GetProperty("ordersByStatus").EnumerateArray()
            .ToDictionary(row => row.GetProperty("status").GetString()!, row => row.GetProperty("count").GetInt32());
        Assert.Equal((start, end), source.Period);
        Assert.Equal(new[] { paid, underpaid }.Order(), source.RequestedOrderIds!.Order());
        Assert.Equal(5, data.GetProperty("totalOrders").GetInt32());
        Assert.Equal(5, byStatus.Values.Sum());
        Assert.Equal(1, byStatus["PENDING"]);
        Assert.Equal(1, byStatus["APPROVED"]);
        Assert.Equal(0, byStatus["SHIPPING"]);
        Assert.Equal(2, byStatus["DELIVERED"]);
        Assert.Equal(1, byStatus["CANCELLED"]);
        Assert.Equal(500_000L, data.GetProperty("pendingOrderValue").GetInt64());
        Assert.Equal(1, data.GetProperty("deliveredAndPaidOrderCount").GetInt32());
    }

    [Fact]
    public async Task Empty_period_includes_all_statuses_without_querying_payments()
    {
        OrderStatisticsTestSource source = new OrderStatisticsTestSource([], []);
        JsonElement result = await GetAsync(source, December, HttpStatusCode.OK);
        JsonElement data = result.GetProperty("data");
        JsonElement statuses = data.GetProperty("ordersByStatus");

        Assert.Equal(5, statuses.GetArrayLength());
        Assert.All(statuses.EnumerateArray(), row => Assert.Equal(0, row.GetProperty("count").GetInt32()));
        Assert.Equal(0, data.GetProperty("totalOrders").GetInt32());
        Assert.Null(source.RequestedOrderIds);
    }

    [Fact]
    public async Task Invalid_dates_are_rejected_before_reading_orders()
    {
        OrderStatisticsTestSource source = new OrderStatisticsTestSource([], []);
        JsonElement result = await GetAsync(source, "?FromDate=2026-12-31&ToDate=2026-12-01",
            HttpStatusCode.BadRequest);

        Assert.Equal("BAD_REQUEST", result.GetProperty("code").GetString());
        Assert.Null(source.Period);
    }

    [Fact]
    public async Task Unknown_order_status_fails_the_report()
    {
        OrderStatisticsTestSource source = new OrderStatisticsTestSource(
            [new StatisticsOrder(Guid.NewGuid(), (ReportOrderStatus)99, 500_000,
                new DateTimeOffset(2026, 12, 3, 0, 0, 0, TimeSpan.Zero))], []);
        JsonElement result = await GetAsync(source, December, HttpStatusCode.InternalServerError);

        Assert.Equal("REPORTING_ORDERS_INVALID_SOURCE_DATA", result.GetProperty("code").GetString());
        Assert.Null(source.RequestedOrderIds);
    }

    [Fact]
    public async Task Missing_provider_returns_service_unavailable()
    {
        JsonElement result = await GetAsync(null, December, HttpStatusCode.ServiceUnavailable);
        Assert.Equal("REPORTING_ORDERS_SOURCE_UNAVAILABLE", result.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Reads_orders_from_ordering_and_requests_payments_only_for_delivered_orders()
    {
        await using OrderSqliteStore store = await OrderSqliteStore.CreateAsync();
        DateTimeOffset from = new DateTimeOffset(2026, 11, 30, 17, 0, 0, TimeSpan.Zero);
        DateTimeOffset to = from.AddDays(31);
        Guid customer = Guid.NewGuid();
        await store.AddOrderAsync(customer, OrderStatus.APPROVED, from);
        await store.AddOrderAsync(customer, OrderStatus.DELIVERED, to);
        Guid historicalId = await store.AddOrderAsync(customer, OrderStatus.DELIVERED, from.AddTicks(-1));
        OrderReportingQuery orderQuery = new OrderReportingQuery(store.Db);
        List<OrderReportingRow> historicalRows = await orderQuery.GetByIdsAsync([historicalId, Guid.NewGuid()],
            CancellationToken.None);
        OrderReportingRow historical = Assert.Single(historicalRows);
        Assert.Equal(historicalId, historical.Id);
        Assert.Equal("DELIVERED", historical.Status);
        Assert.Equal(from.AddTicks(-1), historical.CreatedAt);
        Action<IServiceCollection> configure = services =>
        {
            services.AddSingleton<OrderingDbContext>(store.Db);
            IntegrationRegistration.RegisterModule(services);
            services.RemoveAll<IOrderStatisticsPayments>();
            services.AddSingleton<IOrderStatisticsPayments, UnavailablePaymentsForTest>();
        };

        JsonElement result = await GetAsync(null, December, HttpStatusCode.OK, configure);
        JsonElement data = result.GetProperty("data");
        Assert.Equal(1, data.GetProperty("totalOrders").GetInt32());
        Assert.Equal(210_000L, data.GetProperty("pendingOrderValue").GetInt64());
        Assert.Equal(0, data.GetProperty("deliveredAndPaidOrderCount").GetInt32());

        JsonElement unavailable = await GetAsync(null, "?FromDate=2027-01-01&ToDate=2027-01-01",
            HttpStatusCode.ServiceUnavailable, configure);
        Assert.Equal("REPORTING_ORDERS_SOURCE_UNAVAILABLE", unavailable.GetProperty("code").GetString());
    }

    private static async Task<JsonElement> GetAsync(OrderStatisticsTestSource? source, string query,
        HttpStatusCode expectedStatus, Action<IServiceCollection>? configure = null)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = "Testing"
        });
        builder.WebHost.UseTestServer();
        CommonRegistration.RegisterModule(builder.Services, builder.Configuration);
        ReportingRegistration.RegisterModule(builder.Services, builder.Configuration);
        if (source != null)
        {
            builder.Services.AddSingleton<IOrderStatisticsSource>(source);
            builder.Services.AddSingleton<IOrderStatisticsPayments>(source);
        }
        configure?.Invoke(builder.Services);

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
        using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, Route + query);
        request.Headers.Add("X-Test-Actor", Guid.NewGuid().ToString());
        request.Headers.Add("X-Test-Role", "Business Admin");
        using HttpResponseMessage response = await client.SendAsync(request);
        string body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expectedStatus, $"Expected {expectedStatus}, got {response.StatusCode}. {body}");
        using JsonDocument document = JsonDocument.Parse(body);
        return document.RootElement.Clone();
    }

    private sealed class UnavailablePaymentsForTest : IOrderStatisticsPayments
    {
        public Task<List<SuccessfulOrderPayment>> ReadSuccessfulPaymentsAsync(List<Guid> orderIds,
            CancellationToken cancellationToken)
        {
            return Task.FromException<List<SuccessfulOrderPayment>>(new OrderStatisticsSourceUnavailableException());
        }
    }

    private sealed class OrderStatisticsTestSource : IOrderStatisticsSource, IOrderStatisticsPayments
    {
        private readonly List<StatisticsOrder> _orders;
        private readonly List<SuccessfulOrderPayment> _payments;

        internal OrderStatisticsTestSource(List<StatisticsOrder> orders, List<SuccessfulOrderPayment> payments)
        {
            _orders = orders;
            _payments = payments;
        }

        internal (DateTimeOffset From, DateTimeOffset To)? Period { get; private set; }
        internal List<Guid>? RequestedOrderIds { get; private set; }

        public Task<List<StatisticsOrder>> ReadOrdersAsync(DateTimeOffset fromInclusive, DateTimeOffset toExclusive,
            CancellationToken cancellationToken)
        {
            Period = (fromInclusive, toExclusive);
            return Task.FromResult(_orders);
        }

        public Task<List<SuccessfulOrderPayment>> ReadSuccessfulPaymentsAsync(List<Guid> orderIds,
            CancellationToken cancellationToken)
        {
            RequestedOrderIds = orderIds;
            return Task.FromResult(_payments);
        }
    }
}

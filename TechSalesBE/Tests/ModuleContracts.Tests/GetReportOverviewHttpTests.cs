using System.Net;
using System.Text.Json;
using CommonModule.Presentation.Middlewares;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ReportingModule.Application.Ports;
using ReportingModule.Domain.ValueObjects;
using Xunit;
using CommonRegistration = CommonModule.Presentation.ModuleRegistration.ModuleRegistration;
using ReportingRegistration = ReportingModule.Presentation.ModuleRegistration.ModuleRegistration;

namespace ModuleContracts.Tests;

public sealed class GetReportOverviewHttpTests
{
    private const string Route = "/api/admin/reports/overview";
    private const string December = "?FromDate=2026-12-01&ToDate=2026-12-31";

    [Fact]
    public async Task Uses_later_event_once_and_offsets_only_eligible_returns()
    {
        DateTimeOffset first = new DateTimeOffset(2026, 11, 28, 0, 0, 0, TimeSpan.Zero);
        DateTimeOffset inside = first.AddDays(7);
        Guid order = Guid.NewGuid();
        Guid historical = Guid.NewGuid();
        Guid cancelled = Guid.NewGuid();
        Guid repair = Guid.NewGuid();
        Guid waiting = Guid.NewGuid();
        CashFlowRefund returned = new CashFlowRefund(Guid.NewGuid(), "ORDER_RETURN", historical, Guid.NewGuid(),
            200_000, inside);
        RevenueSourceData data = new RevenueSourceData(
            [
                new RevenueOrder(order, ReportOrderStatus.DELIVERED, 2_000_000, first),
                new RevenueOrder(historical, ReportOrderStatus.DELIVERED, 1_000_000, first),
                new RevenueOrder(cancelled, ReportOrderStatus.CANCELLED, 500_000, null)
            ],
            [
                new RevenueRepair(repair, [new RevenueRepairItem(true, 300_000, inside),
                    new RevenueRepairItem(true, 0, first)]),
                new RevenueRepair(waiting, [new RevenueRepairItem(true, 300_000, null)])
            ],
            [
                new RevenuePayment(Guid.NewGuid(), RevenuePaymentType.ORDER, order, 2_000_000, inside),
                new RevenuePayment(Guid.NewGuid(), RevenuePaymentType.ORDER, order, 2_000_000, inside.AddDays(1)),
                new RevenuePayment(Guid.NewGuid(), RevenuePaymentType.ORDER, order, 1, first),
                new RevenuePayment(Guid.NewGuid(), RevenuePaymentType.ORDER, historical, 1_000_000, first),
                new RevenuePayment(Guid.NewGuid(), RevenuePaymentType.REPAIR, repair, 300_000, first),
                new RevenuePayment(Guid.NewGuid(), RevenuePaymentType.REPAIR, waiting, 300_000, first)
            ],
            [returned, returned, new CashFlowRefund(Guid.NewGuid(), "ORDER_CANCELATION", cancelled, null,
                500_000, inside)]);

        JsonElement result = (await GetAsync(new RevenueTestSource(data), December, HttpStatusCode.OK))
            .GetProperty("data");
        Assert.Equal(2_000_000L, result.GetProperty("salesRevenue").GetInt64());
        Assert.Equal(300_000L, result.GetProperty("repairRevenue").GetInt64());
        Assert.Equal(2_300_000L, result.GetProperty("grossRevenue").GetInt64());
        Assert.Equal(200_000L, result.GetProperty("recognizedRevenueRefundAmount").GetInt64());
        Assert.Equal(2_100_000L, result.GetProperty("netRevenue").GetInt64());
        Assert.Equal(1, result.GetProperty("recognizedOrderCount").GetInt32());
        Assert.Equal(1, result.GetProperty("recognizedRepairCount").GetInt32());
    }

    [Fact]
    public async Task A_delivered_order_without_a_real_delivery_timestamp_fails_the_report()
    {
        Guid orderId = Guid.NewGuid();
        DateTimeOffset paidAt = new DateTimeOffset(2026, 12, 2, 0, 0, 0, TimeSpan.Zero);
        RevenueSourceData data = new RevenueSourceData(
            [new RevenueOrder(orderId, ReportOrderStatus.DELIVERED, 100_000, null)], [],
            [new RevenuePayment(Guid.NewGuid(), RevenuePaymentType.ORDER, orderId, 100_000, paidAt)], []);
        JsonElement result = await GetAsync(new RevenueTestSource(data), December, HttpStatusCode.InternalServerError);
        Assert.Equal("REPORTING_REVENUE_INVALID_SOURCE_DATA", result.GetProperty("code").GetString());
    }

    [Fact]
    public async Task An_unconfigured_source_returns_service_unavailable()
    {
        JsonElement result = await GetAsync(null, December, HttpStatusCode.ServiceUnavailable);
        Assert.Equal("REPORTING_REVENUE_SOURCE_UNAVAILABLE", result.GetProperty("code").GetString());
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 200_000)]
    [InlineData(1, 200_000)]
    public async Task Refund_offsets_revenue_only_at_or_after_recognition(int refundOffset, int expected)
    {
        DateTimeOffset paid = new DateTimeOffset(2026, 12, 15, 0, 0, 0, TimeSpan.Zero);
        Guid order = Guid.NewGuid();
        RevenueTestSource source = new RevenueTestSource(new RevenueSourceData(
            [new RevenueOrder(order, ReportOrderStatus.DELIVERED, 1_000_000, paid.AddDays(-2))], [],
            [new RevenuePayment(Guid.NewGuid(), RevenuePaymentType.ORDER, order, 1_000_000, paid)],
            [new CashFlowRefund(Guid.NewGuid(), "ORDER_RETURN", order, Guid.NewGuid(), 200_000,
                paid.AddDays(refundOffset))]));

        JsonElement result = await GetAsync(source, December, HttpStatusCode.OK);
        Assert.Equal((long)expected, result.GetProperty("data").GetProperty("recognizedRevenueRefundAmount").GetInt64());
    }

    internal static async Task<JsonElement> GetAsync(IRevenueSource? source, string query,
        HttpStatusCode expectedStatus, string route = Route)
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
            builder.Services.AddSingleton(source);
        }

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
        using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, route + query);
        request.Headers.Add("X-Test-Actor", Guid.NewGuid().ToString());
        request.Headers.Add("X-Test-Role", "Business Admin");
        using HttpResponseMessage response = await client.SendAsync(request);
        string body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expectedStatus, $"Expected {expectedStatus}, got {response.StatusCode}. {body}");
        using JsonDocument document = JsonDocument.Parse(body);
        return document.RootElement.Clone();
    }

    internal sealed class RevenueTestSource : IRevenueSource
    {
        private readonly RevenueSourceData _data;

        internal RevenueTestSource(RevenueSourceData data)
        {
            _data = data;
        }

        public Task<RevenueSourceData> ReadAsync(DateTimeOffset fromInclusive, DateTimeOffset toExclusive,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(_data);
        }
    }
}

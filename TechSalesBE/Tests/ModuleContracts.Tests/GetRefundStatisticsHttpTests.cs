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

public sealed class GetRefundStatisticsHttpTests
{
    private const string Route = "/api/admin/reports/refunds";
    private const string December = "?FromDate=2026-12-01&ToDate=2026-12-31";

    [Fact]
    public async Task Groups_by_completion_or_creation_and_counts_only_eligible_revenue_offsets()
    {
        DateTimeOffset before = new DateTimeOffset(2026, 11, 15, 0, 0, 0, TimeSpan.Zero);
        DateTimeOffset within = before.AddDays(20);
        Guid delivered = Guid.NewGuid();
        Guid cancelled = Guid.NewGuid();
        CashFlowRefund returned = new CashFlowRefund(Guid.NewGuid(), "ORDER_RETURN", delivered, Guid.NewGuid(),
            300_000, within);
        RefundStatisticsSourceData source = new RefundStatisticsSourceData(
            [new RevenueOrder(delivered, ReportOrderStatus.DELIVERED, 1_000_000, before),
                new RevenueOrder(cancelled, ReportOrderStatus.CANCELLED, 200_000, null)],
            [new RevenuePayment(Guid.NewGuid(), RevenuePaymentType.ORDER, delivered, 1_000_000, before)],
            [returned, returned, new CashFlowRefund(Guid.NewGuid(), "ORDER_CANCELATION", cancelled, null, 200_000, within),
                new CashFlowRefund(Guid.NewGuid(), "ORDER_CANCELATION", cancelled, null, 90_000, before)],
            [
                new NonSuccessfulRefund(Guid.NewGuid(), "ORDER_CANCELATION", cancelled, null, "PENDING", 100_000, within),
                new NonSuccessfulRefund(Guid.NewGuid(), "ORDER_CANCELATION", cancelled, null, "PENDING", 50_000, before),
                new NonSuccessfulRefund(Guid.NewGuid(), "ORDER_RETURN", delivered, Guid.NewGuid(), "FAILED", 60_000, within),
                new NonSuccessfulRefund(Guid.NewGuid(), "ORDER_CANCELATION", cancelled, null, "CANCELLED", 70_000, within)
            ]);

        JsonElement data = (await GetAsync(new RefundTestSource(source), December, HttpStatusCode.OK)).GetProperty("data");
        Assert.Equal(300_000L, data.GetProperty("successfulReturnRefundAmount").GetInt64());
        Assert.Equal(200_000L, data.GetProperty("cancelledOrderRefundAmount").GetInt64());
        Assert.Equal(500_000L, data.GetProperty("totalSuccessfulRefundAmount").GetInt64());
        Assert.Equal(300_000L, data.GetProperty("recognizedRevenueRefundAmount").GetInt64());
        Assert.Equal(100_000L, data.GetProperty("pendingRefundAmount").GetInt64());
        JsonElement success = data.GetProperty("successfulRefundsInPeriod");
        Assert.Equal(2, success.GetArrayLength());
        Assert.All(success.EnumerateArray(), row =>
        {
            Assert.Equal(1, row.GetProperty("count").GetInt32());
            Assert.Equal("SUCCESS", row.GetProperty("status").GetString());
        });
        JsonElement other = data.GetProperty("nonSuccessfulRefundsCreatedInPeriod");
        Assert.Equal(3, other.GetArrayLength());
        Assert.Equal(100_000L, other.EnumerateArray().Single(row => row.GetProperty("status").GetString() == "PENDING")
            .GetProperty("amount").GetInt64());
    }

    [Fact]
    public async Task A_pending_return_without_its_return_ticket_fails_the_report()
    {
        DateTimeOffset timestamp = new DateTimeOffset(2026, 12, 3, 0, 0, 0, TimeSpan.Zero);
        Guid order = Guid.NewGuid();
        RefundStatisticsSourceData source = new RefundStatisticsSourceData(
            [new RevenueOrder(order, ReportOrderStatus.DELIVERED, 1_000_000, timestamp)], [], [],
            [new NonSuccessfulRefund(Guid.NewGuid(), "ORDER_RETURN", order, null, "PENDING", 100_000, timestamp)]);
        JsonElement result = await GetAsync(new RefundTestSource(source), December, HttpStatusCode.InternalServerError);
        Assert.Equal("REPORTING_REVENUE_INVALID_SOURCE_DATA", result.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Missing_source_is_reported_as_unavailable()
    {
        JsonElement result = await GetAsync(null, December, HttpStatusCode.ServiceUnavailable);
        Assert.Equal("REPORTING_REFUNDS_SOURCE_UNAVAILABLE", result.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Pending_returns_do_not_require_the_delivery_timestamp_used_for_revenue()
    {
        DateTimeOffset at = new DateTimeOffset(2026, 12, 3, 0, 0, 0, TimeSpan.Zero);
        Guid historicalOrder = Guid.NewGuid();
        RefundStatisticsSourceData source = new RefundStatisticsSourceData(
            [new RevenueOrder(historicalOrder, ReportOrderStatus.DELIVERED, 500_000, null)], [], [],
            [new NonSuccessfulRefund(Guid.NewGuid(), "ORDER_RETURN", historicalOrder, Guid.NewGuid(),
                "PENDING", 100_000, at)]);

        JsonElement result = (await GetAsync(new RefundTestSource(source), December, HttpStatusCode.OK))
            .GetProperty("data");
        Assert.Equal(100_000L, result.GetProperty("pendingRefundAmount").GetInt64());
        Assert.Equal(0L, result.GetProperty("recognizedRevenueRefundAmount").GetInt64());
        Assert.Equal(0L, result.GetProperty("totalSuccessfulRefundAmount").GetInt64());
    }

    private static async Task<JsonElement> GetAsync(IRefundStatisticsSource? source, string query,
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

    private sealed class RefundTestSource : IRefundStatisticsSource
    {
        private readonly RefundStatisticsSourceData _data;

        internal RefundTestSource(RefundStatisticsSourceData data)
        {
            _data = data;
        }

        public Task<RefundStatisticsSourceData> ReadAsync(DateTimeOffset fromInclusive, DateTimeOffset toExclusive,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(_data);
        }
    }
}

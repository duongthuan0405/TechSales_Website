using System.Net;
using System.Text.Json;
using CommonModule.Presentation.Middlewares;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ReportingModule.Application.Ports;
using ReportingModule.Domain.ValueObjects;
using Xunit;
using CommonRegistration = CommonModule.Presentation.ModuleRegistration.ModuleRegistration;
using ReportingRegistration = ReportingModule.Presentation.ModuleRegistration.ModuleRegistration;

namespace ModuleContracts.Tests;

public sealed class GetCashFlowStatisticsHttpTests
{
    private const string Route = "/api/admin/reports/cash-flow";
    private const string December = "?FromDate=2026-12-01&ToDate=2026-12-31";

    [Fact]
    public async Task Counts_distinct_transaction_ids_and_uses_independent_completion_dates()
    {
        DateTimeOffset start = new DateTimeOffset(2026, 11, 30, 17, 0, 0, TimeSpan.Zero);
        DateTimeOffset end = new DateTimeOffset(2026, 12, 31, 17, 0, 0, TimeSpan.Zero);
        Guid order = Guid.NewGuid();
        CashFlowPayment firstPayment = new CashFlowPayment(Guid.NewGuid(), "ORDER", order, 500_000, start);
        CashFlowRefund returnRefund = new CashFlowRefund(Guid.NewGuid(), "ORDER_RETURN", Guid.NewGuid(),
            Guid.NewGuid(), 200_000, end.AddTicks(-1));
        CashFlowTestSource source = new CashFlowTestSource(new CashFlowTransactions(
            [
                firstPayment, firstPayment,
                new CashFlowPayment(Guid.NewGuid(), "ORDER", order, 500_000, start.AddHours(1)),
                new CashFlowPayment(Guid.NewGuid(), "REPAIR", order, 300_000, end.AddTicks(-1)),
                new CashFlowPayment(Guid.NewGuid(), "ORDER", Guid.NewGuid(), 900_000, start.AddTicks(-1)),
                new CashFlowPayment(Guid.NewGuid(), "ORDER", Guid.NewGuid(), 900_000, end)
            ],
            [
                returnRefund, returnRefund,
                new CashFlowRefund(Guid.NewGuid(), "ORDER_CANCELATION", order, null, 500_000, start),
                new CashFlowRefund(Guid.NewGuid(), "ORDER_CANCELATION", order, null, 900_000, end)
            ]));
        await using WebApplication app = await StartAsync(source);
        using HttpResponseMessage response = await GetAsync(app, December, "Business Admin");

        JsonElement data = (await ReadResponseAsync(response, HttpStatusCode.OK)).GetProperty("data");
        Assert.Equal(1_000_000L, data.GetProperty("orderCollectedAmount").GetInt64());
        Assert.Equal(300_000L, data.GetProperty("repairCollectedAmount").GetInt64());
        Assert.Equal(1_300_000L, data.GetProperty("totalCollectedAmount").GetInt64());
        Assert.Equal(200_000L, data.GetProperty("returnRefundAmount").GetInt64());
        Assert.Equal(500_000L, data.GetProperty("cancellationRefundAmount").GetInt64());
        Assert.Equal(700_000L, data.GetProperty("totalRefundedAmount").GetInt64());
        Assert.Equal(600_000L, data.GetProperty("netCollectedAmount").GetInt64());
        Assert.Equal(3, data.GetProperty("successfulPaymentCount").GetInt32());
        Assert.Equal(2, data.GetProperty("successfulRefundCount").GetInt32());
        Assert.Equal((start, end), source.LastPeriod);
    }

    [Fact]
    public async Task A_refund_for_money_collected_in_an_earlier_period_can_produce_a_negative_net()
    {
        Guid order = Guid.NewGuid();
        CashFlowTestSource source = new CashFlowTestSource(new CashFlowTransactions(
            [new CashFlowPayment(Guid.NewGuid(), "ORDER", order, 500_000,
                new DateTimeOffset(2026, 11, 28, 8, 0, 0, TimeSpan.Zero))],
            [new CashFlowRefund(Guid.NewGuid(), "ORDER_CANCELATION", order, null, 500_000,
                new DateTimeOffset(2026, 12, 3, 8, 0, 0, TimeSpan.Zero))]));
        await using WebApplication app = await StartAsync(source);
        using HttpResponseMessage response = await GetAsync(app, December, "Business Admin");

        JsonElement data = (await ReadResponseAsync(response, HttpStatusCode.OK)).GetProperty("data");
        Assert.Equal(0L, data.GetProperty("totalCollectedAmount").GetInt64());
        Assert.Equal(500_000L, data.GetProperty("totalRefundedAmount").GetInt64());
        Assert.Equal(-500_000L, data.GetProperty("netCollectedAmount").GetInt64());
    }

    [Fact]
    public async Task An_empty_period_returns_zero_totals_and_counts()
    {
        await using WebApplication app = await StartAsync(new CashFlowTestSource(new CashFlowTransactions([], [])));
        using HttpResponseMessage response = await GetAsync(app, December, "Technical Admin");

        JsonElement data = (await ReadResponseAsync(response, HttpStatusCode.OK)).GetProperty("data");
        Assert.Equal(9, data.EnumerateObject().Count());
        Assert.All(data.EnumerateObject(), property => Assert.Equal(0L, property.Value.GetInt64()));
    }

    [Theory]
    [InlineData("")]
    [InlineData("?FromDate=2026-12-01")]
    [InlineData("?ToDate=2026-12-01")]
    [InlineData("?FromDate=01/12/2026&ToDate=2026-12-31")]
    [InlineData("?FromDate=2026-12-1&ToDate=2026-12-31")]
    [InlineData("?FromDate=2026-02-30&ToDate=2026-12-31")]
    [InlineData("?FromDate=2026-12-31&ToDate=2026-12-01")]
    public async Task Invalid_dates_are_rejected_before_reading_the_source(string query)
    {
        CashFlowTestSource source = new CashFlowTestSource(new CashFlowTransactions([], []));
        await using WebApplication app = await StartAsync(source);
        using HttpResponseMessage response = await GetAsync(app, query, "Business Admin");

        JsonElement result = await ReadResponseAsync(response, HttpStatusCode.BadRequest);
        Assert.Equal("BAD_REQUEST", result.GetProperty("code").GetString());
        Assert.Null(source.LastPeriod);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Customer", HttpStatusCode.Forbidden)]
    [InlineData("Staff", HttpStatusCode.Forbidden)]
    public async Task Only_the_reporting_roles_can_access_the_endpoint(string? role, HttpStatusCode expected)
    {
        CashFlowTestSource source = new CashFlowTestSource(new CashFlowTransactions([], []));
        await using WebApplication app = await StartAsync(source);
        using HttpResponseMessage response = await GetAsync(app, December, role);

        Assert.Equal(expected, response.StatusCode);
        Assert.Null(source.LastPeriod);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("ORDER", false)]
    [InlineData("UNKNOWN", true)]
    public async Task Incomplete_or_unknown_successful_transactions_fail_the_report(string? type, bool hasTimestamp)
    {
        DateTimeOffset? completedAt = hasTimestamp
            ? new DateTimeOffset(2026, 12, 3, 8, 0, 0, TimeSpan.Zero)
            : null;
        CashFlowTestSource source = new CashFlowTestSource(new CashFlowTransactions(
            [new CashFlowPayment(Guid.NewGuid(), type, Guid.NewGuid(), 500_000, completedAt)], []));
        await using WebApplication app = await StartAsync(source);
        using HttpResponseMessage response = await GetAsync(app, December, "Business Admin");

        JsonElement result = await ReadResponseAsync(response, HttpStatusCode.InternalServerError);
        Assert.Equal("REPORTING_CASH_FLOW_INVALID_SOURCE_DATA", result.GetProperty("code").GetString());
    }

    [Fact]
    public async Task A_return_refund_requires_the_return_ticket_link()
    {
        CashFlowTestSource source = new CashFlowTestSource(new CashFlowTransactions([],
            [new CashFlowRefund(Guid.NewGuid(), "ORDER_RETURN", Guid.NewGuid(), null, 500_000,
                new DateTimeOffset(2026, 12, 3, 8, 0, 0, TimeSpan.Zero))]));
        await using WebApplication app = await StartAsync(source);
        using HttpResponseMessage response = await GetAsync(app, December, "Business Admin");

        JsonElement result = await ReadResponseAsync(response, HttpStatusCode.InternalServerError);
        Assert.Equal("REPORTING_CASH_FLOW_INVALID_SOURCE_DATA", result.GetProperty("code").GetString());
    }

    [Fact]
    public async Task A_repeated_transaction_id_with_conflicting_amounts_fails_the_report()
    {
        CashFlowPayment payment = new CashFlowPayment(Guid.NewGuid(), "ORDER", Guid.NewGuid(), 500_000,
            new DateTimeOffset(2026, 12, 3, 8, 0, 0, TimeSpan.Zero));
        CashFlowTestSource source = new CashFlowTestSource(new CashFlowTransactions(
            [payment, payment with { Amount = 300_000 }], []));
        await using WebApplication app = await StartAsync(source);
        using HttpResponseMessage response = await GetAsync(app, December, "Business Admin");

        JsonElement result = await ReadResponseAsync(response, HttpStatusCode.InternalServerError);
        Assert.Equal("REPORTING_CASH_FLOW_INVALID_SOURCE_DATA", result.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Missing_provider_returns_service_unavailable()
    {
        await using WebApplication app = await StartAsync();
        using HttpResponseMessage response = await GetAsync(app, December, "Business Admin");

        JsonElement result = await ReadResponseAsync(response, HttpStatusCode.ServiceUnavailable);
        Assert.Equal("REPORTING_CASH_FLOW_SOURCE_UNAVAILABLE", result.GetProperty("code").GetString());
    }

    private static async Task<WebApplication> StartAsync(ICashFlowTransactions? source = null)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = "Testing"
        });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        CommonRegistration.RegisterModule(builder.Services, builder.Configuration);
        ReportingRegistration.RegisterModule(builder.Services, builder.Configuration);
        if (source != null)
        {
            builder.Services.AddSingleton(source);
        }

        builder.Services.AddAuthentication("ReportingTest")
            .AddScheme<AuthenticationSchemeOptions, OrderingTestAuthenticationHandler>("ReportingTest", _ => { });
        builder.Services.AddAuthorization();
        WebApplication app = builder.Build();
        app.UseMiddleware<GlobalExceptionMiddleware>();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        return app;
    }

    private static async Task<HttpResponseMessage> GetAsync(WebApplication app, string query, string? role)
    {
        using HttpClient client = app.GetTestClient();
        using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, Route + query);
        if (role != null)
        {
            request.Headers.Add("X-Test-Actor", Guid.NewGuid().ToString());
            request.Headers.Add("X-Test-Role", role);
        }

        return await client.SendAsync(request);
    }

    private static async Task<JsonElement> ReadResponseAsync(HttpResponseMessage response, HttpStatusCode expectedStatus)
    {
        string body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expectedStatus, $"Expected {expectedStatus}, got {response.StatusCode}. {body}");
        using JsonDocument document = JsonDocument.Parse(body);
        return document.RootElement.Clone();
    }

    private sealed class CashFlowTestSource : ICashFlowTransactions
    {
        private readonly CashFlowTransactions _transactions;

        internal CashFlowTestSource(CashFlowTransactions transactions)
        {
            _transactions = transactions;
        }

        internal (DateTimeOffset From, DateTimeOffset To)? LastPeriod { get; private set; }

        public Task<CashFlowTransactions> ReadAsync(DateTimeOffset fromInclusive, DateTimeOffset toExclusive,
            CancellationToken cancellationToken)
        {
            LastPeriod = (fromInclusive, toExclusive);
            return Task.FromResult(_transactions);
        }
    }
}

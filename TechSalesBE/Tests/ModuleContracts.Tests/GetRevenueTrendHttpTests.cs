using System.Net;
using System.Text.Json;
using ReportingModule.Domain.ValueObjects;
using Xunit;
using static ModuleContracts.Tests.GetReportOverviewHttpTests;

namespace ModuleContracts.Tests;

public sealed class GetRevenueTrendHttpTests
{
    private const string Route = "/api/admin/reports/revenue-trend";

    [Fact]
    public async Task Groups_by_vietnamese_day_fills_gaps_and_matches_overview()
    {
        const string query = "?FromDate=2026-12-01&ToDate=2026-12-04";
        DateTimeOffset saleAt = new DateTimeOffset(2026, 12, 1, 17, 0, 0, TimeSpan.Zero);
        Guid order = Guid.NewGuid();
        RevenueTestSource source = new RevenueTestSource(new RevenueSourceData(
            [new RevenueOrder(order, ReportOrderStatus.DELIVERED, 1_000_000, saleAt.AddHours(-1))], [],
            [new RevenuePayment(Guid.NewGuid(), RevenuePaymentType.ORDER, order, 1_000_000, saleAt)],
            [new CashFlowRefund(Guid.NewGuid(), "ORDER_RETURN", order, Guid.NewGuid(), 200_000, saleAt.AddDays(2))]));

        JsonElement periods = (await GetAsync(source, query, HttpStatusCode.OK, Route)).GetProperty("data");
        JsonElement overall = (await GetAsync(source, query, HttpStatusCode.OK)).GetProperty("data");
        Assert.Equal(4, periods.GetArrayLength());
        Assert.Equal("2026-12-01", periods[0].GetProperty("periodStart").GetString());
        Assert.Equal(0L, periods[0].GetProperty("netRevenue").GetInt64());
        Assert.Equal(1_000_000L, periods[1].GetProperty("netRevenue").GetInt64());
        Assert.Equal(0L, periods[2].GetProperty("netRevenue").GetInt64());
        Assert.Equal(-200_000L, periods[3].GetProperty("netRevenue").GetInt64());
        foreach (string field in new[] { "salesRevenue", "repairRevenue", "grossRevenue",
                     "recognizedRevenueRefundAmount", "netRevenue" })
        {
            Assert.Equal(overall.GetProperty(field).GetInt64(),
                periods.EnumerateArray().Sum(period => period.GetProperty(field).GetInt64()));
        }
    }

    [Theory]
    [InlineData("MONTH", "2026-12-01", "2027-01-01")]
    [InlineData("YEAR", "2026-01-01", "2027-01-01")]
    public async Task Partial_periods_have_calendar_labels_but_exclude_transactions_outside_the_query(
        string grouping, string first, string last)
    {
        DateTimeOffset from = new DateTimeOffset(2026, 12, 30, 17, 0, 0, TimeSpan.Zero);
        DateTimeOffset to = from.AddDays(2);
        Guid before = Guid.NewGuid();
        Guid inside = Guid.NewGuid();
        Guid after = Guid.NewGuid();
        RevenueTestSource source = new RevenueTestSource(new RevenueSourceData(
            [
                new RevenueOrder(before, ReportOrderStatus.DELIVERED, 100, from.AddTicks(-1)),
                new RevenueOrder(inside, ReportOrderStatus.DELIVERED, 200, from),
                new RevenueOrder(after, ReportOrderStatus.DELIVERED, 400, to)
            ], [],
            [
                new RevenuePayment(Guid.NewGuid(), RevenuePaymentType.ORDER, before, 100, from.AddTicks(-1)),
                new RevenuePayment(Guid.NewGuid(), RevenuePaymentType.ORDER, inside, 200, from),
                new RevenuePayment(Guid.NewGuid(), RevenuePaymentType.ORDER, after, 400, to)
            ], []));
        JsonElement periods = (await GetAsync(source, $"?FromDate=2026-12-31&ToDate=2027-01-01&GroupBy={grouping}",
            HttpStatusCode.OK, Route)).GetProperty("data");

        Assert.Equal(2, periods.GetArrayLength());
        Assert.Equal(first, periods[0].GetProperty("periodStart").GetString());
        Assert.Equal(last, periods[1].GetProperty("periodStart").GetString());
        Assert.Equal(200L, periods[0].GetProperty("salesRevenue").GetInt64());
        Assert.Equal(0L, periods[1].GetProperty("salesRevenue").GetInt64());
    }

    [Theory]
    [InlineData("WEEK")]
    [InlineData("")]
    public async Task Unsupported_grouping_is_rejected_before_reading_the_source(string grouping)
    {
        JsonElement error = await GetAsync(null, $"?FromDate=2026-12-01&ToDate=2026-12-02&GroupBy={grouping}",
            HttpStatusCode.BadRequest, Route);
        Assert.Equal("BAD_REQUEST", error.GetProperty("code").GetString());
    }
}

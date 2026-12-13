using System.Net;
using System.Text.Json;
using CatalogModule.Contracts;
using ReportingModule.Domain.ValueObjects;
using Xunit;
using static ModuleContracts.Tests.GetTopSellingProductsHttpTests;

namespace ModuleContracts.Tests;

public sealed class GetCategorySalesHttpTests
{
    private const string Route = "/api/admin/reports/category-sales";
    private const string December = "?FromDate=2026-12-01&ToDate=2026-12-31";

    [Fact]
    public async Task Prefers_line_snapshots_then_uses_current_catalog_and_keeps_unknown_goods()
    {
        DateTimeOffset at = new DateTimeOffset(2026, 12, 3, 0, 0, 0, TimeSpan.Zero);
        Guid product = Guid.NewGuid();
        Guid missing = Guid.NewGuid();
        Guid snapshotCategory = Guid.NewGuid();
        Guid currentCategory = Guid.NewGuid();
        Guid order = Guid.NewGuid();
        ProductSalesSourceData source = new ProductSalesSourceData(
            [new ProductSalesOrder(new RevenueOrder(order, ReportOrderStatus.DELIVERED, 450, at),
                [
                    new ProductSalesLine(Guid.NewGuid(), product, 150, 2, 300, snapshotCategory, "Lúc bán"),
                    new ProductSalesLine(Guid.NewGuid(), product, 50, 1, 50),
                    new ProductSalesLine(Guid.NewGuid(), missing, 50, 1, 50)
                ], null)],
            [new RevenuePayment(Guid.NewGuid(), RevenuePaymentType.ORDER, order, 450, at)]);
        CatalogTestSource catalog = new CatalogTestSource(
            [new CatalogProduct(product, "Sản phẩm", "", 900_000, "ACTIVE", Guid.NewGuid(), "",
                currentCategory, "Hiện tại", [])]);

        JsonElement data = (await GetAsync(new ProductSalesTestSource(source), December, HttpStatusCode.OK, Route,
            catalog)).GetProperty("data");
        Assert.Equal(3, data.GetArrayLength());
        Assert.Equal(snapshotCategory, data[0].GetProperty("categoryId").GetGuid());
        Assert.Equal("Lúc bán", data[0].GetProperty("name").GetString());
        Assert.Equal(2L, data[0].GetProperty("quantitySold").GetInt64());
        Assert.Equal(75m, data[0].GetProperty("sharePercentage").GetDecimal());
        JsonElement current = data.EnumerateArray().Single(row => row.GetProperty("name").GetString() == "Hiện tại");
        Assert.Equal(currentCategory, current.GetProperty("categoryId").GetGuid());
        Assert.Equal(12.5m, current.GetProperty("sharePercentage").GetDecimal());
        JsonElement unknown = data.EnumerateArray().Single(row => row.GetProperty("name").GetString() == "Không xác định");
        Assert.Equal(JsonValueKind.Null, unknown.GetProperty("categoryId").ValueKind);
        Assert.Equal(50L, unknown.GetProperty("goodsSalesBeforeRefund").GetInt64());
        Assert.Equal(400L, data.EnumerateArray().Sum(row => row.GetProperty("goodsSalesBeforeRefund").GetInt64()));
        Assert.Equal(new[] { product, missing }.Order(), catalog.RequestedIds.Order());
    }

    [Fact]
    public async Task A_zero_goods_total_keeps_quantities_and_returns_zero_share()
    {
        DateTimeOffset at = new DateTimeOffset(2026, 12, 3, 0, 0, 0, TimeSpan.Zero);
        Guid order = Guid.NewGuid();
        ProductSalesSourceData source = new ProductSalesSourceData(
            [new ProductSalesOrder(new RevenueOrder(order, ReportOrderStatus.DELIVERED, 50, at),
                [new ProductSalesLine(Guid.NewGuid(), Guid.NewGuid(), 100, 2, null, Guid.NewGuid(), "Miễn phí")], 200)],
            [new RevenuePayment(Guid.NewGuid(), RevenuePaymentType.ORDER, order, 50, at)]);
        CatalogTestSource catalog = new CatalogTestSource([]);
        JsonElement result = (await GetAsync(new ProductSalesTestSource(source), December, HttpStatusCode.OK,
            Route, catalog)).GetProperty("data")[0];

        Assert.Equal(2L, result.GetProperty("quantitySold").GetInt64());
        Assert.Equal(0L, result.GetProperty("goodsSalesBeforeRefund").GetInt64());
        Assert.Equal(0m, result.GetProperty("sharePercentage").GetDecimal());
        Assert.Empty(catalog.RequestedIds);
    }

    [Fact]
    public async Task A_valid_request_with_no_sales_adapter_returns_service_unavailable()
    {
        JsonElement result = await GetAsync(null, December, HttpStatusCode.ServiceUnavailable, Route);
        Assert.Equal("REPORTING_PRODUCT_SALES_SOURCE_UNAVAILABLE", result.GetProperty("code").GetString());
    }
}

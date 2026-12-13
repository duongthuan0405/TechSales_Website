using System.Net;
using System.Text.Json;
using CatalogModule.Contracts;
using ReportingModule.Domain.ValueObjects;
using Xunit;
using static ModuleContracts.Tests.GetTopSellingProductsHttpTests;

namespace ModuleContracts.Tests;

public sealed class GetBrandSalesHttpTests
{
    private const string Route = "/api/admin/reports/brand-sales";
    private const string December = "?FromDate=2026-12-01&ToDate=2026-12-31";

    [Fact]
    public async Task Groups_by_brand_independent_of_category_and_reconciles_goods_totals()
    {
        DateTimeOffset at = new DateTimeOffset(2026, 12, 3, 0, 0, 0, TimeSpan.Zero);
        Guid product = Guid.NewGuid();
        Guid missing = Guid.NewGuid();
        Guid snapshotBrand = Guid.NewGuid();
        Guid currentBrand = Guid.NewGuid();
        Guid order = Guid.NewGuid();
        ProductSalesSourceData source = new ProductSalesSourceData(
            [new ProductSalesOrder(new RevenueOrder(order, ReportOrderStatus.DELIVERED, 350, at),
                [
                    new ProductSalesLine(Guid.NewGuid(), product, 50, 2, 100, Guid.NewGuid(), "Danh mục A",
                        snapshotBrand, "Hãng lúc bán"),
                    new ProductSalesLine(Guid.NewGuid(), product, 50, 1, 50, Guid.NewGuid(), "Danh mục B",
                        snapshotBrand, "Hãng lúc bán"),
                    new ProductSalesLine(Guid.NewGuid(), product, 100, 1, 100),
                    new ProductSalesLine(Guid.NewGuid(), missing, 50, 1, 50)
                ], null)],
            [new RevenuePayment(Guid.NewGuid(), RevenuePaymentType.ORDER, order, 350, at)]);
        CatalogTestSource catalog = new CatalogTestSource(
            [new CatalogProduct(product, "Sản phẩm", "", 900_000, "ACTIVE", currentBrand, "Hãng hiện tại",
                Guid.NewGuid(), "Danh mục hiện tại", [])]);

        JsonElement data = (await GetAsync(new ProductSalesTestSource(source), December, HttpStatusCode.OK, Route,
            catalog)).GetProperty("data");
        Assert.Equal(3, data.GetArrayLength());
        Assert.Equal(snapshotBrand, data[0].GetProperty("brandId").GetGuid());
        Assert.Equal("Hãng lúc bán", data[0].GetProperty("brandName").GetString());
        Assert.Equal(3L, data[0].GetProperty("quantitySold").GetInt64());
        Assert.Equal(150L, data[0].GetProperty("goodsSalesBeforeRefund").GetInt64());
        Assert.Equal(50m, data[0].GetProperty("sharePercentage").GetDecimal());
        Assert.Equal(currentBrand, data[1].GetProperty("brandId").GetGuid());
        Assert.Equal(33.3m, data[1].GetProperty("sharePercentage").GetDecimal());
        Assert.Equal(JsonValueKind.Null, data[2].GetProperty("brandId").ValueKind);
        Assert.Equal("Không xác định", data[2].GetProperty("brandName").GetString());
        Assert.Equal(16.7m, data[2].GetProperty("sharePercentage").GetDecimal());
        Assert.Equal(new[] { product, missing }.Order(), catalog.RequestedIds.Order());

        JsonElement categories = (await GetAsync(new ProductSalesTestSource(source), December, HttpStatusCode.OK,
            "/api/admin/reports/category-sales", catalog)).GetProperty("data");
        Assert.Equal(300L, data.EnumerateArray().Sum(row => row.GetProperty("goodsSalesBeforeRefund").GetInt64()));
        Assert.Equal(300L, categories.EnumerateArray().Sum(row => row.GetProperty("goodsSalesBeforeRefund").GetInt64()));
    }

    [Fact]
    public async Task Zero_goods_total_retains_quantities_and_uses_zero_share()
    {
        DateTimeOffset at = new DateTimeOffset(2026, 12, 3, 0, 0, 0, TimeSpan.Zero);
        Guid order = Guid.NewGuid();
        ProductSalesSourceData source = new ProductSalesSourceData(
            [new ProductSalesOrder(new RevenueOrder(order, ReportOrderStatus.DELIVERED, 50, at),
                [new ProductSalesLine(Guid.NewGuid(), Guid.NewGuid(), 100, 2, null,
                    BrandIdAtSale: Guid.NewGuid(), BrandNameAtSale: "Miễn phí")], 200)],
            [new RevenuePayment(Guid.NewGuid(), RevenuePaymentType.ORDER, order, 50, at)]);
        CatalogTestSource catalog = new CatalogTestSource([]);
        JsonElement row = (await GetAsync(new ProductSalesTestSource(source), December, HttpStatusCode.OK,
            Route, catalog)).GetProperty("data")[0];

        Assert.Equal(2L, row.GetProperty("quantitySold").GetInt64());
        Assert.Equal(0L, row.GetProperty("goodsSalesBeforeRefund").GetInt64());
        Assert.Equal(0m, row.GetProperty("sharePercentage").GetDecimal());
        Assert.Empty(catalog.RequestedIds);
    }

    [Fact]
    public async Task A_valid_request_with_no_sales_adapter_returns_service_unavailable()
    {
        JsonElement result = await GetAsync(null, December, HttpStatusCode.ServiceUnavailable, Route);
        Assert.Equal("REPORTING_PRODUCT_SALES_SOURCE_UNAVAILABLE", result.GetProperty("code").GetString());
    }
}

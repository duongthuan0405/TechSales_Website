using System.Net;
using System.Text.Json;
using CatalogModule.Contracts;
using TechSalesBE.WebAPI.Integration;
using CommonModule.Presentation.Middlewares;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ReportingModule.Application.Ports;
using ReportingModule.Domain.ValueObjects;
using Xunit;
using CommonRegistration = CommonModule.Presentation.ModuleRegistration.ModuleRegistration;
using ReportingRegistration = ReportingModule.Presentation.ModuleRegistration.ModuleRegistration;

namespace ModuleContracts.Tests;

public sealed class GetTopSellingProductsHttpTests
{
    private const string Route = "/api/admin/reports/top-products";
    private const string December = "?FromDate=2026-12-01&ToDate=2026-12-31";

    [Fact]
    public async Task Ranks_by_quantity_allocates_remainders_by_line_id_and_resolves_only_names()
    {
        DateTimeOffset at = new DateTimeOffset(2026, 12, 3, 0, 0, 0, TimeSpan.Zero);
        Guid firstProduct = Guid.Parse("00000000-0000-0000-0000-000000000001");
        Guid secondProduct = Guid.Parse("00000000-0000-0000-0000-000000000002");
        Guid firstOrder = Guid.NewGuid();
        Guid secondOrder = Guid.NewGuid();
        CatalogTestSource catalog = new CatalogTestSource(
            [new CatalogProduct(secondProduct, "Sản phẩm B", "", 900_000, "ACTIVE", Guid.NewGuid(), "",
                Guid.NewGuid(), "", [])]);
        ProductSalesSourceData sales = new ProductSalesSourceData(
            [
                new ProductSalesOrder(new RevenueOrder(firstOrder, ReportOrderStatus.DELIVERED, 29, at),
                    [new ProductSalesLine(firstProduct, firstProduct, 10, 2, null),
                    new ProductSalesLine(secondProduct, secondProduct, 20, 1, null)], 11),
                new ProductSalesOrder(new RevenueOrder(secondOrder, ReportOrderStatus.DELIVERED, 9, at),
                    [new ProductSalesLine(Guid.NewGuid(), secondProduct, 10, 1, 9)], null)
            ],
            [new RevenuePayment(Guid.NewGuid(), RevenuePaymentType.ORDER, firstOrder, 29, at),
                new RevenuePayment(Guid.NewGuid(), RevenuePaymentType.ORDER, secondOrder, 9, at)]);
        JsonElement data = (await GetAsync(new ProductSalesTestSource(sales), December, HttpStatusCode.OK,
            catalog: catalog)).GetProperty("data");

        Assert.Equal(2, data.GetArrayLength());
        Assert.Equal(firstProduct, data[0].GetProperty("productId").GetGuid());
        Assert.Equal("Không xác định", data[0].GetProperty("name").GetString());
        Assert.Equal(2L, data[0].GetProperty("quantitySold").GetInt64());
        Assert.Equal(14L, data[0].GetProperty("goodsSalesBeforeRefund").GetInt64());
        Assert.Equal(secondProduct, data[1].GetProperty("productId").GetGuid());
        Assert.Equal("Sản phẩm B", data[1].GetProperty("name").GetString());
        Assert.Equal(24L, data[1].GetProperty("goodsSalesBeforeRefund").GetInt64());

        JsonElement top = (await GetAsync(new ProductSalesTestSource(sales), December + "&Top=1", HttpStatusCode.OK,
            catalog: catalog)).GetProperty("data");
        Assert.Equal(1, top.GetArrayLength());
        Assert.Equal(firstProduct, Assert.Single(catalog.RequestedIds));
    }

    [Fact]
    public async Task Missing_goods_discount_breakdown_is_a_source_error()
    {
        DateTimeOffset at = new DateTimeOffset(2026, 12, 3, 0, 0, 0, TimeSpan.Zero);
        Guid order = Guid.NewGuid();
        ProductSalesSourceData data = new ProductSalesSourceData(
            [new ProductSalesOrder(new RevenueOrder(order, ReportOrderStatus.DELIVERED, 10, at),
                [new ProductSalesLine(Guid.NewGuid(), Guid.NewGuid(), 10, 1, null)], null)],
            [new RevenuePayment(Guid.NewGuid(), RevenuePaymentType.ORDER, order, 10, at)]);
        JsonElement result = await GetAsync(new ProductSalesTestSource(data), December, HttpStatusCode.InternalServerError);
        Assert.Equal("REPORTING_REVENUE_INVALID_SOURCE_DATA", result.GetProperty("code").GetString());
    }

    [Theory]
    [InlineData("&Top=0")]
    [InlineData("&Top=51")]
    public async Task Out_of_range_top_is_rejected(string top)
    {
        JsonElement result = await GetAsync(null, December + top, HttpStatusCode.BadRequest);
        Assert.Equal("BAD_REQUEST", result.GetProperty("code").GetString());
    }

    [Fact]
    public async Task A_valid_request_with_no_sales_adapter_returns_service_unavailable()
    {
        JsonElement result = await GetAsync(null, December, HttpStatusCode.ServiceUnavailable);
        Assert.Equal("REPORTING_PRODUCT_SALES_SOURCE_UNAVAILABLE", result.GetProperty("code").GetString());
    }

    internal static async Task<JsonElement> GetAsync(IProductSalesSource? source, string query,
        HttpStatusCode expectedStatus, string route = Route, IProductCatalog? catalog = null)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = "Testing"
        });
        builder.WebHost.UseTestServer();
        CommonRegistration.RegisterModule(builder.Services, builder.Configuration);
        IntegrationRegistration.RegisterModule(builder.Services, builder.Environment);
        builder.Services.RemoveAll<IProductSalesSource>();
        ReportingRegistration.RegisterModule(builder.Services, builder.Configuration);
        builder.Services.AddSingleton<IProductCatalog>(catalog ?? new CatalogTestSource([]));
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

    internal sealed class ProductSalesTestSource : IProductSalesSource
    {
        private readonly ProductSalesSourceData _data;

        internal ProductSalesTestSource(ProductSalesSourceData data)
        {
            _data = data;
        }

        public Task<ProductSalesSourceData> ReadAsync(DateTimeOffset fromInclusive, DateTimeOffset toExclusive,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(_data);
        }
    }

    internal sealed class CatalogTestSource : IProductCatalog
    {
        private readonly List<CatalogProduct> _products;

        internal CatalogTestSource(List<CatalogProduct> products)
        {
            _products = products;
        }

        internal List<Guid> RequestedIds { get; private set; } = [];

        public Task<List<CatalogProduct>> GetProductsAsync(List<Guid> productIds, CancellationToken cancellationToken)
        {
            RequestedIds = productIds;
            return Task.FromResult(_products.Where(product => productIds.Contains(product.Id)).ToList());
        }
    }
}

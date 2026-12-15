using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using OrderingModule.Infrastructure.Persistence;
using OrderingModule.Infrastructure.Persistence.Models;
using TechSalesBE.WebAPI.Integration;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class OrderReturnPricingSnapshotTests
{
    [Fact]
    public void Discount_snapshot_migration_only_adds_one_nullable_column_without_backfilling_historical_values()
    {
        using OrderingDbContext db = new OrderingDbContext(new DbContextOptionsBuilder<OrderingDbContext>()
            .UseNpgsql("Host=unused;Database=unused").Options);
        IMigrationsAssembly assembly = db.GetService<IMigrationsAssembly>();
        var migrationType = assembly.Migrations.Single(migration => migration.Key.EndsWith("_AddOrderProductDiscountSnapshot", StringComparison.Ordinal));
        Migration migration = assembly.CreateMigration(migrationType.Value, db.Database.ProviderName!);
        AddColumnOperation operation = Assert.IsType<AddColumnOperation>(Assert.Single(migration.UpOperations));
        Assert.Equal("ProductDiscountAmount", operation.Name);
        Assert.Equal("ordering", operation.Schema);
        Assert.True(operation.IsNullable);
        Assert.Null(operation.DefaultValue);
        Assert.Null(operation.DefaultValueSql);
    }

    [Theory]
    [InlineData(null, 0, 0)]
    [InlineData("PRODUCT", 10000, 10000)]
    [InlineData("SHIPPING", 3000, 0)]
    public async Task Checkout_persists_product_discount_attribution_without_changing_totals(string? scope, long discount, long productDiscount)
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync();
        if (scope != null)
        {
            app.Mocks.Vouchers["SAVE10"] = app.Mocks.Vouchers["SAVE10"] with { Scope = scope };
        }
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, "/api/orders", OrderingCheckoutMockData.CustomerId, new
        {
            Items = new[] { new { ProductId = OrderingCheckoutMockData.ProductId, Quantity = 1 } },
            AddressId = OrderingCheckoutMockData.AddressId, TransactionMethodId = OrderingCheckoutMockData.CashMethodId,
            VoucherCode = scope == null ? null : "SAVE10", ProductDiscountAmount = 999999
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(130000 - discount, json.RootElement.GetProperty("data").GetProperty("totalAmount").GetInt64());
        OrderDbModel stored = await app.WithDatabaseAsync(db => db.Orders.AsNoTracking().SingleAsync());
        Assert.Equal(discount, stored.DiscountAmount);
        Assert.Equal(productDiscount, stored.ProductDiscountAmount);
        Assert.Equal(130000 - discount, stored.TotalAmount);
    }
}

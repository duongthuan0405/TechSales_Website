using System.Net;
using System.Text.Json;
using InventoryModule.Contracts;
using InventoryModule.Domain.Enums;
using InventoryModule.Infrastructure.Persistence;
using InventoryModule.Infrastructure.Persistence.Models;
using InventoryModule.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderingModule.Domain.Enums;
using OrderingModule.Infrastructure.Persistence.Models;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class OrderSerialSuggestionsHttpTests
{
    [Theory]
    [InlineData("Staff")]
    [InlineData("Business Admin")]
    [InlineData("Technical Admin")]
    public async Task Suggests_exact_quantities_for_each_product_without_pagination_or_writes(string role)
    {
        await using var stock = await StockFixture.CreateAsync();
        Guid productA = Guid.NewGuid();
        Guid productB = Guid.NewGuid();
        await stock.AddAsync(productA, "A-003", ProductUnitStatus.IN_STOCK);
        await stock.AddAsync(productA, "A-001", ProductUnitStatus.IN_STOCK);
        await stock.AddAsync(productA, "A-002", ProductUnitStatus.IN_STOCK);
        await stock.AddAsync(productA, "A-000", ProductUnitStatus.RESERVED);
        await stock.AddAsync(productB, "B-SOLD", ProductUnitStatus.SOLD);
        await stock.AddAsync(productB, "B-DAMAGED", ProductUnitStatus.DAMAGED);
        await stock.AddAsync(productB, "B-002", ProductUnitStatus.IN_STOCK);
        await stock.AddAsync(productB, "B-001", ProductUnitStatus.IN_STOCK);
        await using var app = await OrderingHttpTestApp.CreateAsync(stock.Register);
        Guid order = await SeedOrderAsync(app, OrderStatus.PENDING, (productA, 2), (productB, 1));

        for (int attempt = 0; attempt < 2; attempt++)
        {
            using var response = await app.SendAsync(HttpMethod.Get, $"/api/orders/management/{order}/serial-suggestions", Guid.NewGuid(), role: role);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var data = json.RootElement.GetProperty("data");
            Assert.Equal(order, data.GetProperty("orderId").GetGuid());
            Assert.False(data.TryGetProperty("pageNumber", out _));
            var units = data.GetProperty("units").EnumerateArray().ToList();
            Assert.Equal(3, units.Count);
            var a = units.Where(unit => unit.GetProperty("productId").GetGuid() == productA).Select(unit => unit.GetProperty("serialNumber").GetString()).ToList();
            Assert.Equal(new[] { "A-001", "A-002" }, a);
            Assert.Equal("B-001", Assert.Single(units, unit => unit.GetProperty("productId").GetGuid() == productB).GetProperty("serialNumber").GetString());
        }
        Assert.Equal(5, await stock.Db.ProductUnits.CountAsync(unit => unit.Status == ProductUnitStatus.IN_STOCK));
        Assert.Equal(1, await stock.Db.ProductUnits.CountAsync(unit => unit.Status == ProductUnitStatus.RESERVED));
        Assert.Empty(await stock.Db.Set<OrderReservationDbModel>().ToListAsync());
        await app.WithDatabaseAsync(async db =>
        {
            Assert.Equal(OrderStatus.PENDING, (await db.Orders.SingleAsync(row => row.Id == order)).Status);
            Assert.Empty(await db.OrderItemUnits.Where(unit => unit.OrderId == order).ToListAsync());
            return true;
        });
    }

    [Fact]
    public async Task Insufficient_serials_rejects_whole_suggestion_without_mutating_stock()
    {
        await using var stock = await StockFixture.CreateAsync();
        Guid product = Guid.NewGuid();
        await stock.AddAsync(product, "ONLY-ONE", ProductUnitStatus.IN_STOCK);
        await using var app = await OrderingHttpTestApp.CreateAsync(stock.Register);
        Guid order = await SeedOrderAsync(app, OrderStatus.PENDING, (product, 2));
        using var response = await app.SendAsync(HttpMethod.Get, $"/api/orders/management/{order}/serial-suggestions", Guid.NewGuid(), role: "Staff");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(ProductUnitStatus.IN_STOCK, (await stock.Db.ProductUnits.AsNoTracking().SingleAsync()).Status);
    }

    [Theory]
    [InlineData((int)OrderStatus.APPROVED)]
    [InlineData((int)OrderStatus.SHIPPING)]
    [InlineData((int)OrderStatus.DELIVERED)]
    [InlineData((int)OrderStatus.CANCELLED)]
    public async Task Only_pending_orders_can_request_assignment_suggestions(int state)
    {
        await using var stock = await StockFixture.CreateAsync();
        await using var app = await OrderingHttpTestApp.CreateAsync(stock.Register);
        Guid order = await SeedOrderAsync(app, (OrderStatus)state, (Guid.NewGuid(), 1));
        using var response = await app.SendAsync(HttpMethod.Get, $"/api/orders/management/{order}/serial-suggestions", Guid.NewGuid(), role: "Staff");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Endpoint_checks_role_order_existence_and_identifier()
    {
        await using var stock = await StockFixture.CreateAsync();
        await using var app = await OrderingHttpTestApp.CreateAsync(stock.Register);
        string path = $"/api/orders/management/{Guid.NewGuid()}/serial-suggestions";
        using var anonymous = await app.SendAsync(HttpMethod.Get, path);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        using var customer = await app.SendAsync(HttpMethod.Get, path, Guid.NewGuid(), role: "Customer");
        Assert.Equal(HttpStatusCode.Forbidden, customer.StatusCode);
        using var missing = await app.SendAsync(HttpMethod.Get, path, Guid.NewGuid(), role: "Staff");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        using var empty = await app.SendAsync(HttpMethod.Get, $"/api/orders/management/{Guid.Empty}/serial-suggestions", Guid.NewGuid(), role: "Staff");
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
    }

    private static Task<Guid> SeedOrderAsync(OrderingHttpTestApp app, OrderStatus status, params (Guid ProductId, int Quantity)[] items)
    {
        return app.WithDatabaseAsync(async db =>
        {
            Guid orderId = Guid.NewGuid();
            db.Orders.Add(new OrderDbModel
            {
                Id = orderId, UserId = Guid.NewGuid(), Status = status, TotalProductAmount = items.Sum(item => 100000L * item.Quantity),
                TotalAmount = items.Sum(item => 100000L * item.Quantity), ShippingAddressSnapshot = "Địa chỉ đơn hàng", CreatedAt = DateTimeOffset.UtcNow,
                Items = items.Select(item => new OrderItemDbModel { OrderId = orderId, ProductId = item.ProductId, Quantity = item.Quantity, Price = 100000 }).ToList()
            });
            await db.SaveChangesAsync();
            return orderId;
        });
    }

    private sealed class StockFixture : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        public InventoryDbContext Db { get; }

        private StockFixture(SqliteConnection connection, InventoryDbContext db)
        {
            _connection = connection;
            Db = db;
        }

        public static async Task<StockFixture> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            var db = new InventoryDbContext(new DbContextOptionsBuilder<InventoryDbContext>().UseSqlite(connection).Options);
            await db.Database.EnsureCreatedAsync();
            return new StockFixture(connection, db);
        }

        public void Register(IServiceCollection services)
        {
            services.AddSingleton<IAvailableProductUnits>(new AvailableProductUnits(Db));
        }

        public async Task AddAsync(Guid product, string serial, ProductUnitStatus status)
        {
            Db.ProductUnits.Add(new ProductUnitDbModel { ProductId = product, SerialNumber = serial, Status = status });
            await Db.SaveChangesAsync();
        }

        public async ValueTask DisposeAsync()
        {
            await Db.DisposeAsync();
            await _connection.DisposeAsync();
        }
    }
}

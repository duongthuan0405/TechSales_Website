using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderingModule.Application.Repositories;
using OrderingModule.Domain.Entities;
using OrderingModule.Infrastructure.Persistence;
using OrderingModule.Infrastructure.Repositories;
using OrderingModule.Domain.Enums;
using OrderingModule.Infrastructure.Persistence.Models;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class ManualApprovalHttpTests
{
    [Fact]
    public async Task Only_management_roles_can_submit_serials()
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync(UseSqliteLifecycle);
        var request = new { units = new[] { new { productId = Guid.NewGuid(), serialNumber = "MANUAL-001" } } };
        string path = $"/api/orders/management/{Guid.NewGuid()}/approve";
        using var anonymous = await app.SendAsync(HttpMethod.Post, path, body: request);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        using var customer = await app.SendAsync(HttpMethod.Post, path, Guid.NewGuid(), request, "Customer");
        Assert.Equal(HttpStatusCode.Forbidden, customer.StatusCode);
    }

    [Theory]
    [InlineData("Staff")]
    [InlineData("Business Admin")]
    [InlineData("Technical Admin")]
    public async Task Approval_persists_exact_manual_serial_and_same_payload_can_be_retried(string role)
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync(UseSqliteLifecycle);
        Guid orderId = Guid.NewGuid();
        Guid product = Guid.NewGuid();
        await SeedAsync(app, orderId, product);
        app.SetCashPayment(orderId);
        var request = new { units = new[] { new { productId = product, serialNumber = "MANUAL-SERIAL-987" } } };

        using var first = await app.SendAsync(HttpMethod.Post, $"/api/orders/management/{orderId}/approve", Guid.NewGuid(), request, role);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        using var repeated = await app.SendAsync(HttpMethod.Post, $"/api/orders/management/{orderId}/approve", Guid.NewGuid(), request, role);
        Assert.Equal(HttpStatusCode.OK, repeated.StatusCode);
        await app.WithDatabaseAsync(async db =>
        {
            Assert.Equal(OrderStatus.APPROVED, (await db.Orders.SingleAsync(row => row.Id == orderId)).Status);
            var unit = Assert.Single(await db.OrderItemUnits.Where(row => row.OrderId == orderId).ToListAsync());
            Assert.Equal("MANUAL-SERIAL-987", unit.SerialNumber);
            Assert.Equal(product, unit.ProductId);
            return true;
        });
        using var changed = await app.SendAsync(HttpMethod.Post, $"/api/orders/management/{orderId}/approve", Guid.NewGuid(),
            new { units = new[] { new { productId = product, serialNumber = "OTHER-SERIAL" } } }, role);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, changed.StatusCode);
    }

    [Fact]
    public async Task Approval_requires_serial_body_and_does_not_auto_assign_when_omitted()
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync(UseSqliteLifecycle);
        Guid orderId = Guid.NewGuid();
        await SeedAsync(app, orderId, Guid.NewGuid());
        app.SetCashPayment(orderId);
        foreach (object request in new object[] { new { }, new { units = Array.Empty<object>() } })
        {
            using var result = await app.SendAsync(HttpMethod.Post, $"/api/orders/management/{orderId}/approve", Guid.NewGuid(), request, "Staff");
            Assert.Equal(HttpStatusCode.BadRequest, result.StatusCode);
        }
        await app.WithDatabaseAsync(async db =>
        {
            Assert.Equal(OrderStatus.PENDING, (await db.Orders.SingleAsync(row => row.Id == orderId)).Status);
            Assert.Empty(await db.OrderItemUnits.Where(row => row.OrderId == orderId).ToListAsync());
            return true;
        });
    }

    internal static void UseSqliteLifecycle(IServiceCollection services)
    {
        services.AddScoped<IOrderRepository, SqliteApprovalRepository>();
    }

    // This HTTP test checks binding, roles, validation and persistence, not PostgreSQL row locking.
    private sealed class SqliteApprovalRepository : IOrderRepository
    {
        private readonly OrderingDbContext _db;
        private readonly OrderRepository _inner;

        public SqliteApprovalRepository(OrderingDbContext db)
        {
            _db = db;
            _inner = new OrderRepository(db);
        }

        public Task<Order?> GetByIdAsync(Guid id, CancellationToken ct) => _inner.GetByIdAsync(id, ct);
        public Task<Order?> GetByIdForUpdateAsync(Guid id, CancellationToken ct) => _inner.GetByIdAsync(id, ct);
        public Task<List<OrderItem>> GetItemsByOrderIdAsync(Guid id, CancellationToken ct) => _inner.GetItemsByOrderIdAsync(id, ct);
        public Task<OrderPage> GetPageAsync(OrderQueryFilter filter, CancellationToken ct) => _inner.GetPageAsync(filter, ct);
        public Task AddAsync(Order order, CancellationToken ct) => _inner.AddAsync(order, ct);
        public Task AddOrderItemUnitsAsync(List<OrderItemUnit> units, CancellationToken ct) => _inner.AddOrderItemUnitsAsync(units, ct);
        public Task SaveChangesAsync(CancellationToken ct) => _inner.SaveChangesAsync(ct);

        public async Task UpdateAsync(Order order, CancellationToken ct)
        {
            var row = await _db.Orders.SingleAsync(row => row.Id == order.Id, ct);
            row.Status = order.Status;
            row.UpdatedAt = order.UpdatedAt;
            row.DeliveredAt = order.DeliveredAt;
        }
    }

    private static Task<bool> SeedAsync(OrderingHttpTestApp app, Guid orderId, Guid product)
    {
        return app.WithDatabaseAsync(async db =>
        {
            db.Orders.Add(new OrderDbModel
            {
                Id = orderId, UserId = Guid.NewGuid(), Status = OrderStatus.PENDING,
                TotalProductAmount = 100000, TotalAmount = 100000, ShippingAddressSnapshot = "Địa chỉ thật của đơn",
                CreatedAt = DateTimeOffset.UtcNow,
                Items = new List<OrderItemDbModel> { new OrderItemDbModel { OrderId = orderId, ProductId = product, Quantity = 1, Price = 100000 } }
            });
            await db.SaveChangesAsync();
            return true;
        });
    }
}

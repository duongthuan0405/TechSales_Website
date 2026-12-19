using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OrderingModule.Domain.Enums;
using OrderingModule.Infrastructure.Persistence.Models;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class OrderDeliveryHttpTests
{
    [Theory]
    [InlineData("Staff")]
    [InlineData("Business Admin")]
    [InlineData("Technical Admin")]
    public async Task Management_can_ship_then_deliver_without_body_and_retry_each_step(string role)
    {
        await using var app = await OrderingHttpTestApp.CreateAsync(ManualApprovalHttpTests.UseSqliteLifecycle);
        Guid orderId = await SeedAsync(app, OrderStatus.APPROVED, true);
        DateTimeOffset? firstDelivery = null;
        foreach (string action in new[] { "ship", "ship", "deliver", "deliver" })
        {
            using var response = await app.SendAsync(HttpMethod.Post, $"/api/orders/management/{orderId}/{action}", Guid.NewGuid(), role: role);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal(action == "ship" ? "SHIPPING" : "DELIVERED", json.RootElement.GetProperty("data").GetProperty("status").GetString());
            var timestamps = await app.WithDatabaseAsync(db => db.Orders.Where(row => row.Id == orderId)
                .Select(row => new { row.UpdatedAt, row.DeliveredAt }).SingleAsync());
            if (action == "ship")
            {
                Assert.Null(timestamps.DeliveredAt);
            }
            else
            {
                Assert.NotNull(timestamps.DeliveredAt);
                firstDelivery ??= timestamps.DeliveredAt;
                Assert.Equal(firstDelivery, timestamps.DeliveredAt);
                Assert.Equal(timestamps.UpdatedAt, timestamps.DeliveredAt);
            }
        }
        Assert.Equal(OrderStatus.DELIVERED, await app.WithDatabaseAsync(db => db.Orders.Where(row => row.Id == orderId).Select(row => row.Status).SingleAsync()));
    }

    [Theory]
    [InlineData("ship", (int)OrderStatus.PENDING)]
    [InlineData("deliver", (int)OrderStatus.PENDING)]
    [InlineData("deliver", (int)OrderStatus.APPROVED)]
    [InlineData("ship", (int)OrderStatus.CANCELLED)]
    public async Task Cannot_skip_steps_or_ship_cancelled_order(string action, int stateValue)
    {
        await using var app = await OrderingHttpTestApp.CreateAsync(ManualApprovalHttpTests.UseSqliteLifecycle);
        OrderStatus state = (OrderStatus)stateValue;
        Guid orderId = await SeedAsync(app, state, true);
        using var response = await app.SendAsync(HttpMethod.Post, $"/api/orders/management/{orderId}/{action}", Guid.NewGuid(), role: "Staff");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(state, await app.WithDatabaseAsync(db => db.Orders.Where(row => row.Id == orderId).Select(row => row.Status).SingleAsync()));
    }

    [Fact]
    public async Task Shipping_requires_serials_already_assigned()
    {
        await using var app = await OrderingHttpTestApp.CreateAsync(ManualApprovalHttpTests.UseSqliteLifecycle);
        Guid orderId = await SeedAsync(app, OrderStatus.APPROVED, false);
        using var response = await app.SendAsync(HttpMethod.Post, $"/api/orders/management/{orderId}/ship", Guid.NewGuid(), role: "Staff");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Theory]
    [InlineData("ship")]
    [InlineData("deliver")]
    public async Task Endpoints_require_management_role_and_existing_order(string action)
    {
        await using var app = await OrderingHttpTestApp.CreateAsync(ManualApprovalHttpTests.UseSqliteLifecycle);
        string path = $"/api/orders/management/{Guid.NewGuid()}/{action}";
        using var anonymous = await app.SendAsync(HttpMethod.Post, path);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        using var customer = await app.SendAsync(HttpMethod.Post, path, Guid.NewGuid(), role: "Customer");
        Assert.Equal(HttpStatusCode.Forbidden, customer.StatusCode);
        using var staff = await app.SendAsync(HttpMethod.Post, path, Guid.NewGuid(), role: "Staff");
        Assert.Equal(HttpStatusCode.NotFound, staff.StatusCode);
    }

    private static Task<Guid> SeedAsync(OrderingHttpTestApp app, OrderStatus status, bool serialAssigned)
    {
        return app.WithDatabaseAsync(async db =>
        {
            Guid orderId = Guid.NewGuid();
            Guid product = Guid.NewGuid();
            var item = new OrderItemDbModel { OrderId = orderId, ProductId = product, Price = 100000, Quantity = 1 };
            if (serialAssigned)
            {
                item.Units.Add(new OrderItemUnitDbModel { OrderId = orderId, ProductId = product, SerialNumber = "DELIVERY-001" });
            }
            db.Orders.Add(new OrderDbModel
            {
                Id = orderId, UserId = Guid.NewGuid(), Status = status, TotalProductAmount = 100000, TotalAmount = 100000,
                ShippingAddressSnapshot = "Địa chỉ đơn hàng", CreatedAt = DateTimeOffset.UtcNow,
                Items = new List<OrderItemDbModel> { item }
            });
            await db.SaveChangesAsync();
            return orderId;
        });
    }
}

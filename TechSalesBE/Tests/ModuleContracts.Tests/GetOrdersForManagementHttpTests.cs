using System.Net;
using System.Text.Json;
using OrderingModule.Domain.Enums;
using OrderingModule.Infrastructure.Persistence.Models;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class GetOrdersForManagementHttpTests
{
    [Fact]
    public async Task Staff_can_list_orders_of_different_customers_and_states_without_serials()
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync();
        Guid firstCustomer = Guid.NewGuid();
        Guid secondCustomer = Guid.NewGuid();
        await SeedAsync(app, Guid.NewGuid(), firstCustomer, OrderStatus.PENDING, DateTimeOffset.UtcNow);
        await SeedAsync(app, Guid.NewGuid(), secondCustomer, OrderStatus.CANCELLED, DateTimeOffset.UtcNow);

        using HttpResponseMessage response = await app.SendAsync(
            HttpMethod.Get, "/api/orders/management", Guid.NewGuid(), role: "Staff");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        JsonElement output = await DataAsync(response);
        Assert.Equal(2, output.GetProperty("totalCount").GetInt32());
        List<Guid> customers = output.GetProperty("items").EnumerateArray()
            .Select(order => order.GetProperty("userId").GetGuid()).ToList();
        Assert.Contains(firstCustomer, customers);
        Assert.Contains(secondCustomer, customers);
        foreach (JsonElement order in output.GetProperty("items").EnumerateArray())
        {
            Assert.False(order.TryGetProperty("serialNumbers", out _));
            JsonElement product = Assert.Single(order.GetProperty("items").EnumerateArray());
            Assert.Equal(100_000, product.GetProperty("price").GetInt64());
            Assert.Equal(1, product.GetProperty("quantity").GetInt32());
            Assert.False(product.TryGetProperty("serialNumbers", out _));
        }

        Assert.DoesNotContain("MANAGEMENT-SECRET", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Order_id_customer_and_status_filters_are_combined()
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync();
        Guid orderId = Guid.NewGuid();
        Guid customerId = Guid.NewGuid();
        await SeedAsync(app, orderId, customerId, OrderStatus.APPROVED, DateTimeOffset.UtcNow);
        await SeedAsync(app, Guid.NewGuid(), customerId, OrderStatus.APPROVED, DateTimeOffset.UtcNow);
        await SeedAsync(app, Guid.NewGuid(), Guid.NewGuid(), OrderStatus.APPROVED, DateTimeOffset.UtcNow);

        using HttpResponseMessage match = await app.SendAsync(HttpMethod.Get,
            $"/api/orders/management?orderId={orderId}&customerId={customerId}&status=approved",
            Guid.NewGuid(), role: "Business Admin");

        Assert.Equal(HttpStatusCode.OK, match.StatusCode);
        JsonElement output = await DataAsync(match);
        Assert.Equal(1, output.GetProperty("totalCount").GetInt32());
        Assert.Equal(orderId, Assert.Single(output.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid());

        using HttpResponseMessage wrongCustomer = await app.SendAsync(HttpMethod.Get,
            $"/api/orders/management?orderId={orderId}&customerId={Guid.NewGuid()}",
            Guid.NewGuid(), role: "Staff");
        Assert.Equal(0, (await DataAsync(wrongCustomer)).GetProperty("totalCount").GetInt32());
        using HttpResponseMessage wrongStatus = await app.SendAsync(HttpMethod.Get,
            $"/api/orders/management?orderId={orderId}&status=DELIVERED",
            Guid.NewGuid(), role: "Staff");
        Assert.Equal(0, (await DataAsync(wrongStatus)).GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Inclusive_time_bounds_compare_the_same_utc_instant_with_nonzero_offsets()
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync();
        DateTimeOffset instant = new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
        Guid customerId = Guid.NewGuid();
        Guid expectedId = Guid.NewGuid();
        await SeedAsync(app, Guid.NewGuid(), customerId, OrderStatus.PENDING, instant.AddSeconds(-1));
        await SeedAsync(app, expectedId, customerId, OrderStatus.PENDING, instant);
        await SeedAsync(app, Guid.NewGuid(), customerId, OrderStatus.PENDING, instant.AddSeconds(1));
        await SeedAsync(app, Guid.NewGuid(), customerId, OrderStatus.DELIVERED, instant);
        string bound = Uri.EscapeDataString(instant.ToOffset(TimeSpan.FromHours(7)).ToString("O"));

        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Get,
            $"/api/orders/management?customerId={customerId}&status=PENDING&from={bound}&to={bound}",
            Guid.NewGuid(), role: "Technical Admin");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        JsonElement output = await DataAsync(response);
        Assert.Equal(1, output.GetProperty("totalCount").GetInt32());
        Assert.Equal(expectedId, Assert.Single(output.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task No_matching_order_returns_an_empty_page()
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync();
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Get,
            $"/api/orders/management?orderId={Guid.NewGuid()}", Guid.NewGuid(), role: "Staff");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        JsonElement output = await DataAsync(response);
        Assert.Equal(0, output.GetProperty("totalCount").GetInt32());
        Assert.Equal(0, output.GetProperty("items").GetArrayLength());
    }

    [Theory]
    [InlineData("status=0")]
    [InlineData("status=UNKNOWN")]
    [InlineData("orderId=00000000-0000-0000-0000-000000000000")]
    [InlineData("customerId=00000000-0000-0000-0000-000000000000")]
    [InlineData("pageNumber=0")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    [InlineData("pageNumber=2147483647&pageSize=100")]
    [InlineData("from=2026-12-02T00:00:00Z&to=2026-12-01T00:00:00Z")]
    public async Task Invalid_management_filters_are_rejected_by_the_pipeline(string query)
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync();

        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Get,
            "/api/orders/management?" + query, Guid.NewGuid(), role: "Staff");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        using JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("data").Clone();
    }

    private static Task<bool> SeedAsync(OrderingHttpTestApp app, Guid orderId, Guid customerId,
        OrderStatus status, DateTimeOffset createdAt)
    {
        return app.WithDatabaseAsync(async db =>
        {
            Guid productId = Guid.NewGuid();
            db.Orders.Add(new OrderDbModel
            {
                Id = orderId, UserId = customerId, Status = status,
                TotalProductAmount = 100_000, ShippingFee = 30_000,
                DiscountAmount = 10_000, TotalAmount = 120_000,
                ShippingAddressSnapshot = "Snapshot địa chỉ lịch sử", CreatedAt = createdAt,
                Items = new List<OrderItemDbModel>
                {
                    new OrderItemDbModel
                    {
                        OrderId = orderId, ProductId = productId, Price = 100_000, Quantity = 1,
                        Units = new List<OrderItemUnitDbModel>
                        {
                            new OrderItemUnitDbModel
                            {
                                OrderId = orderId, ProductId = productId,
                                SerialNumber = "MANAGEMENT-SECRET", Status = OrderItemStatus.SOLD
                            }
                        }
                    }
                }
            });
            await db.SaveChangesAsync();
            return true;
        });
    }
}

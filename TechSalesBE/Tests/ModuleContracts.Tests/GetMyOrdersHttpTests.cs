using System.Net;
using System.Text.Json;
using OrderingModule.Domain.Enums;
using OrderingModule.Infrastructure.Persistence.Models;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class GetMyOrdersHttpTests
{
    [Fact]
    public async Task Anonymous_customer_cannot_read_the_order_list()
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync();

        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Get, "/api/orders/my");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Missing_orders_or_no_matching_status_return_an_empty_list()
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync();
        Guid customerId = Guid.NewGuid();

        using HttpResponseMessage empty = await app.SendAsync(HttpMethod.Get, "/api/orders/my", customerId);
        Assert.Equal(HttpStatusCode.OK, empty.StatusCode);
        JsonElement emptyData = await DataAsync(empty);
        Assert.Equal(0, emptyData.GetProperty("totalCount").GetInt32());
        Assert.Equal(0, emptyData.GetProperty("items").GetArrayLength());
        Assert.Equal(1, emptyData.GetProperty("pageNumber").GetInt32());
        Assert.Equal(20, emptyData.GetProperty("pageSize").GetInt32());

        await SeedAsync(app, Guid.NewGuid(), customerId, OrderStatus.PENDING, DateTimeOffset.UtcNow);
        using HttpResponseMessage filtered = await app.SendAsync(
            HttpMethod.Get, "/api/orders/my?status=DELIVERED", customerId);
        Assert.Equal(HttpStatusCode.OK, filtered.StatusCode);
        JsonElement filteredData = await DataAsync(filtered);
        Assert.Equal(0, filteredData.GetProperty("totalCount").GetInt32());
        Assert.Equal(0, filteredData.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task Customer_identity_comes_from_authentication_and_list_does_not_expose_serials()
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync();
        Guid customerId = Guid.NewGuid();
        Guid anotherCustomerId = Guid.NewGuid();
        Guid ownOrderId = Guid.NewGuid();
        await SeedAsync(app, ownOrderId, customerId, OrderStatus.DELIVERED, DateTimeOffset.UtcNow);
        await SeedAsync(app, Guid.NewGuid(), anotherCustomerId, OrderStatus.PENDING, DateTimeOffset.UtcNow);

        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Get,
            $"/api/orders/my?customerId={anotherCustomerId}&userId={anotherCustomerId}", customerId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        JsonElement output = await DataAsync(response);
        Assert.Equal(1, output.GetProperty("totalCount").GetInt32());
        JsonElement order = Assert.Single(output.GetProperty("items").EnumerateArray());
        Assert.Equal(ownOrderId, order.GetProperty("id").GetGuid());
        Assert.False(order.TryGetProperty("serialNumbers", out _));
        JsonElement product = Assert.Single(order.GetProperty("items").EnumerateArray());
        Assert.Equal(100_000, product.GetProperty("price").GetInt64());
        Assert.Equal(1, product.GetProperty("quantity").GetInt32());
        Assert.False(product.TryGetProperty("serialNumbers", out _));
        Assert.DoesNotContain("SERIAL-SECRET", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Status_and_ownership_are_filtered_before_count_and_paging_with_stable_sorting()
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync();
        Guid customerId = Guid.NewGuid();
        DateTimeOffset createdAt = new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
        Guid olderFirst = Guid.Parse("51000000-0000-0000-0000-000000000001");
        Guid olderSecond = Guid.Parse("51000000-0000-0000-0000-000000000002");
        Guid newest = Guid.Parse("01000000-0000-0000-0000-000000000001");
        await SeedAsync(app, olderFirst, customerId, OrderStatus.PENDING, createdAt);
        await SeedAsync(app, olderSecond, customerId, OrderStatus.PENDING, createdAt);
        await SeedAsync(app, newest, customerId, OrderStatus.PENDING, createdAt.AddHours(1));
        await SeedAsync(app, Guid.NewGuid(), customerId, OrderStatus.DELIVERED, createdAt.AddDays(1));
        await SeedAsync(app, Guid.NewGuid(), Guid.NewGuid(), OrderStatus.PENDING, createdAt.AddDays(2));

        List<Guid> returnedIds = new List<Guid>();
        for (int page = 1; page <= 3; page++)
        {
            using HttpResponseMessage response = await app.SendAsync(HttpMethod.Get,
                $"/api/orders/my?status=pending&pageNumber={page}&pageSize=1", customerId);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            JsonElement output = await DataAsync(response);
            Assert.Equal(3, output.GetProperty("totalCount").GetInt32());
            Assert.Equal(page, output.GetProperty("pageNumber").GetInt32());
            JsonElement order = Assert.Single(output.GetProperty("items").EnumerateArray());
            Assert.Equal("PENDING", order.GetProperty("status").GetString());
            returnedIds.Add(order.GetProperty("id").GetGuid());
        }

        Assert.Equal(new List<Guid> { newest, olderSecond, olderFirst }, returnedIds);
    }

    [Theory]
    [InlineData("status=0")]
    [InlineData("status=999")]
    [InlineData("status=UNKNOWN")]
    [InlineData("pageNumber=0")]
    [InlineData("pageNumber=-1")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    [InlineData("pageNumber=2147483647&pageSize=100")]
    public async Task Invalid_status_or_pagination_is_rejected_by_the_pipeline(string query)
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync();

        using HttpResponseMessage response = await app.SendAsync(
            HttpMethod.Get, "/api/orders/my?" + query, Guid.NewGuid());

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
                Id = orderId,
                UserId = customerId,
                Status = status,
                TotalProductAmount = 100_000,
                ShippingFee = 30_000,
                DiscountAmount = 10_000,
                TotalAmount = 120_000,
                ShippingAddressSnapshot = "Địa chỉ tại thời điểm mua",
                CreatedAt = createdAt,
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
                                SerialNumber = "SERIAL-SECRET", Status = OrderItemStatus.SOLD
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

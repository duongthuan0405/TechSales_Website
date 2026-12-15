using System.Net;
using System.Text.Json;
using OrderingModule.Application.Ports;
using OrderingModule.Domain.Enums;
using OrderingModule.Infrastructure.Persistence.Models;
using TechSalesBE.WebAPI.Integration;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class GetMyOrderByIdHttpTests
{
    [Fact]
    public async Task Anonymous_customer_cannot_read_order_details()
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync();

        using HttpResponseMessage response = await app.SendAsync(
            HttpMethod.Get, $"/api/orders/my/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Missing_order_returns_not_found()
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync();

        using HttpResponseMessage response = await app.SendAsync(
            HttpMethod.Get, $"/api/orders/my/{Guid.NewGuid()}", Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Empty_order_id_is_rejected_by_the_validation_pipeline()
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync();

        using HttpResponseMessage response = await app.SendAsync(
            HttpMethod.Get, $"/api/orders/my/{Guid.Empty}", Guid.NewGuid());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Unassigned_serials_are_empty_and_historical_prices_and_address_are_preserved()
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync();
        Guid orderId = Guid.NewGuid();
        Guid customerId = Guid.NewGuid();
        await app.WithDatabaseAsync(async db =>
        {
            db.Orders.Add(new OrderDbModel
            {
                Id = orderId,
                UserId = customerId,
                Status = OrderStatus.SHIPPING,
                TotalProductAmount = 400_000,
                ShippingFee = 30_000,
                DiscountAmount = 10_000,
                TotalAmount = 420_000,
                ShippingAddressSnapshot = "Địa chỉ tại thời điểm mua hàng",
                CreatedAt = new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero),
                Items = new List<OrderItemDbModel>
                {
                    new OrderItemDbModel
                    {
                        OrderId = orderId, ProductId = OrderingCheckoutMockData.ProductId,
                        Price = 200_000, Quantity = 2
                    }
                }
            });
            await db.SaveChangesAsync();
            return true;
        });
        app.Mocks.Products[OrderingCheckoutMockData.ProductId] = new OrderingProduct(
            OrderingCheckoutMockData.ProductId, 999_999, "INACTIVE");
        OrderingShippingQuote currentAddress = app.Mocks.Addresses[OrderingCheckoutMockData.AddressId];
        app.Mocks.Addresses[OrderingCheckoutMockData.AddressId] = currentAddress with
        {
            AddressSnapshot = "Địa chỉ hiện tại đã thay đổi"
        };

        using HttpResponseMessage response = await app.SendAsync(
            HttpMethod.Get, $"/api/orders/my/{orderId}", customerId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement output = document.RootElement.GetProperty("data");
        Assert.Equal("Địa chỉ tại thời điểm mua hàng", output.GetProperty("shippingAddressSnapshot").GetString());
        Assert.Equal(400_000, output.GetProperty("totalProductAmount").GetInt64());
        Assert.Equal(30_000, output.GetProperty("shippingFee").GetInt64());
        Assert.Equal(10_000, output.GetProperty("discountAmount").GetInt64());
        Assert.Equal(420_000, output.GetProperty("totalAmount").GetInt64());
        JsonElement item = Assert.Single(output.GetProperty("items").EnumerateArray());
        Assert.Equal(200_000, item.GetProperty("price").GetInt64());
        Assert.Equal(2, item.GetProperty("quantity").GetInt32());
        Assert.Equal(JsonValueKind.Array, item.GetProperty("serialNumbers").ValueKind);
        Assert.Equal(0, item.GetProperty("serialNumbers").GetArrayLength());
    }
}

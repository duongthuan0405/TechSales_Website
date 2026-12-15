using System.Net;
using System.Text.Json;
using OrderingModule.Application.Ports;
using OrderingModule.Domain.Enums;
using OrderingModule.Infrastructure.Persistence.Models;
using TechSalesBE.WebAPI.Integration;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class GetOrderByIdForManagementHttpTests
{
    [Theory]
    [InlineData(null, 401)]
    [InlineData("Customer", 403)]
    [InlineData("Staff", 200)]
    [InlineData("Business Admin", 200)]
    [InlineData("Technical Admin", 200)]
    public async Task Detail_requires_a_management_role_even_when_the_customer_owns_the_order(
        string? role, int expectedStatus)
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync();
        Guid ownerId = Guid.NewGuid();
        Guid orderId = await SeedAsync(app, ownerId, withSerials: true);
        Guid? actor = null;
        if (role != null)
        {
            actor = Guid.NewGuid();
            if (role == "Customer")
            {
                actor = ownerId;
            }
        }

        using HttpResponseMessage response = await app.SendAsync(
            HttpMethod.Get, $"/api/orders/management/{orderId}", actor, role: role);

        Assert.Equal(expectedStatus, (int)response.StatusCode);
        if (expectedStatus == 200)
        {
            using JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            JsonElement output = document.RootElement.GetProperty("data");
            Assert.Equal(orderId, output.GetProperty("id").GetGuid());
            Assert.Equal(ownerId, output.GetProperty("userId").GetGuid());
            Assert.Equal(2, Assert.Single(output.GetProperty("items").EnumerateArray())
                .GetProperty("serialNumbers").GetArrayLength());
        }
        else
        {
            Assert.DoesNotContain("MANAGER-SERIAL", await response.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task Missing_order_returns_not_found_for_an_authorized_staff_member()
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync();

        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Get,
            $"/api/orders/management/{Guid.NewGuid()}", Guid.NewGuid(), role: "Staff");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Empty_order_id_is_rejected_by_the_registered_validation_pipeline()
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync();

        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Get,
            $"/api/orders/management/{Guid.Empty}", Guid.NewGuid(), role: "Technical Admin");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Detail_preserves_purchase_snapshots_and_returns_an_empty_serial_list_when_unassigned()
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync();
        Guid orderId = await SeedAsync(app, Guid.NewGuid());
        app.Mocks.Products[OrderingCheckoutMockData.ProductId] = new OrderingProduct(
            OrderingCheckoutMockData.ProductId, 999_999, "INACTIVE");
        OrderingShippingQuote current = app.Mocks.Addresses[OrderingCheckoutMockData.AddressId];
        app.Mocks.Addresses[OrderingCheckoutMockData.AddressId] = current with
        {
            AddressSnapshot = "Địa chỉ hiện tại đã thay đổi"
        };

        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Get,
            $"/api/orders/management/{orderId}", Guid.NewGuid(), role: "Business Admin");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement output = document.RootElement.GetProperty("data");
        Assert.Equal("Địa chỉ cũ trong đơn", output.GetProperty("shippingAddressSnapshot").GetString());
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

    private static Task<Guid> SeedAsync(OrderingHttpTestApp app, Guid ownerId, bool withSerials = false)
    {
        return app.WithDatabaseAsync(async db =>
        {
            Guid orderId = Guid.NewGuid();
            List<OrderItemUnitDbModel> units = new List<OrderItemUnitDbModel>();
            if (withSerials)
            {
                foreach (string serial in new List<string> { "MANAGER-SERIAL-A", "MANAGER-SERIAL-B" })
                {
                    units.Add(new OrderItemUnitDbModel
                    {
                        OrderId = orderId, ProductId = OrderingCheckoutMockData.ProductId,
                        SerialNumber = serial, Status = OrderItemStatus.SOLD
                    });
                }
            }

            db.Orders.Add(new OrderDbModel
            {
                Id = orderId, UserId = ownerId, Status = OrderStatus.APPROVED,
                TotalProductAmount = 400_000, ShippingFee = 30_000,
                DiscountAmount = 10_000, TotalAmount = 420_000,
                ShippingAddressSnapshot = "Địa chỉ cũ trong đơn", CreatedAt = DateTimeOffset.UtcNow,
                Items = new List<OrderItemDbModel>
                {
                    new OrderItemDbModel
                    {
                        OrderId = orderId, ProductId = OrderingCheckoutMockData.ProductId,
                        Price = 200_000, Quantity = 2, Units = units
                    }
                }
            });
            await db.SaveChangesAsync();
            return orderId;
        });
    }
}

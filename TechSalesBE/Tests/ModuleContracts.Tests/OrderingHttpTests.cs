using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OrderingModule.Application.Ports;
using OrderingModule.Domain.Enums;
using OrderingModule.Infrastructure.Persistence.Models;
using TechSalesBE.WebAPI.Integration;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class OrderingHttpTests
{
    [Fact]
    public async Task Unauthenticated_create_is_rejected_before_checkout_side_effects()
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync();

        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, "/api/orders", body: CreateBody());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, app.Mocks.ReserveCalls);
        Assert.Equal(0, app.Mocks.VoucherUseCalls);
        Assert.Equal(0, app.Mocks.CartUpdateCalls);
        Assert.Equal(0, await app.WithDatabaseAsync(db => db.Orders.CountAsync()));
    }

    [Fact]
    public async Task Create_uses_the_authenticated_actor_and_server_values_even_when_body_contains_spoofed_fields()
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync();
        object request = new
        {
            items = new List<object> { new { productId = OrderingCheckoutMockData.ProductId, quantity = 1 } },
            addressId = OrderingCheckoutMockData.AddressId,
            userId = OrderingCheckoutMockData.OtherCustomerId,
            totalAmount = 1,
            status = "DELIVERED",
            createdAt = "2000-01-01T00:00:00Z"
        };

        using HttpResponseMessage response = await app.SendAsync(
            HttpMethod.Post, "/api/orders", OrderingCheckoutMockData.CustomerId, request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        JsonElement output = await DataAsync(response);
        Assert.Equal("PENDING", output.GetProperty("status").GetString());
        Assert.Equal(130_000, output.GetProperty("totalAmount").GetInt64());
        Guid id = output.GetProperty("orderId").GetGuid();
        OrderDbModel order = await app.WithDatabaseAsync(db => db.Orders.AsNoTracking()
            .Include(value => value.Items).ThenInclude(item => item.Units).SingleAsync(value => value.Id == id));
        Assert.Equal(OrderingCheckoutMockData.CustomerId, order.UserId);
        Assert.Equal(OrderStatus.PENDING, order.Status);
        Assert.Equal(100_000, Assert.Single(order.Items).Price);
        Assert.Empty(Assert.Single(order.Items).Units);
        Assert.NotEqual(2000, order.CreatedAt.Year);
        Assert.Equal(0, app.Mocks.VoucherUseCalls);
    }

    [Fact]
    public async Task Invalid_inputs_fail_in_validation_before_any_checkout_side_effect()
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync();
        using HttpResponseMessage invalidQuantity = await app.SendAsync(
            HttpMethod.Post, "/api/orders", OrderingCheckoutMockData.CustomerId, CreateBody(quantity: 0));
        Assert.Equal(HttpStatusCode.BadRequest, invalidQuantity.StatusCode);
        Assert.Equal(0, app.Mocks.ReserveCalls);
        Assert.Equal(0, app.Mocks.VoucherUseCalls);
        Assert.Equal(0, app.Mocks.CartUpdateCalls);
        Assert.Equal(0, await app.WithDatabaseAsync(db => db.Orders.CountAsync()));
    }

    [Fact]
    public async Task Save_failure_rolls_back_order_and_restores_mock_stock_and_voucher_without_touching_cart()
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync();
        app.SaveFailure.FailWrites = true;

        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, "/api/orders",
            OrderingCheckoutMockData.CustomerId, CreateBody(quantity: 2, voucherCode: "SAVE10"));

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.DoesNotContain("Simulated order persistence failure", await response.Content.ReadAsStringAsync());
        Assert.Equal(0, await app.WithDatabaseAsync(db => db.Orders.CountAsync()));
        Assert.Empty(app.Mocks.Reservations);
        Assert.Empty(app.Mocks.VoucherUses);
        Assert.Equal(10, app.Mocks.AvailableStock[OrderingCheckoutMockData.ProductId]);
        Assert.Equal(20, app.Mocks.Vouchers["SAVE10"].RemainingUses);
        Assert.Equal(5, app.Mocks.CartQuantities[(OrderingCheckoutMockData.CustomerId, OrderingCheckoutMockData.ProductId)]);
        Assert.Equal(0, app.Mocks.CartUpdateCalls);
        Assert.Equal(1, app.Mocks.ReleaseCalls);
        Assert.Equal(1, app.Mocks.VoucherRestoreCalls);
    }

    [Fact]
    public async Task Cart_failure_after_commit_returns_created_with_an_explicit_warning()
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync();
        app.Mocks.FailCartUpdate = true;

        using HttpResponseMessage response = await app.SendAsync(
            HttpMethod.Post, "/api/orders", OrderingCheckoutMockData.CustomerId, CreateBody());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        JsonElement output = await DataAsync(response);
        Assert.False(output.GetProperty("cartUpdated").GetBoolean());
        Assert.False(string.IsNullOrWhiteSpace(output.GetProperty("warning").GetString()));
        Assert.Equal(1, await app.WithDatabaseAsync(db => db.Orders.CountAsync()));
        Assert.Single(app.Mocks.Reservations);
        Assert.Equal(9, app.Mocks.AvailableStock[OrderingCheckoutMockData.ProductId]);
        Assert.Equal(5, app.Mocks.CartQuantities[(OrderingCheckoutMockData.CustomerId, OrderingCheckoutMockData.ProductId)]);
        Assert.Equal(0, app.Mocks.ReleaseCalls);
        Assert.Equal(0, app.Mocks.VoucherUseCalls);
    }

    private static object CreateBody(int quantity = 1, string? voucherCode = null)
    {
        return new
        {
            items = new List<object> { new { productId = OrderingCheckoutMockData.ProductId, quantity } },
            addressId = OrderingCheckoutMockData.AddressId,
            voucherCode
        };
    }

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        using JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("data").Clone();
    }

}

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

    [Theory]
    [InlineData(null, 401)]
    [InlineData("Customer", 403)]
    [InlineData("Staff", 200)]
    [InlineData("Business Admin", 200)]
    [InlineData("Technical Admin", 200)]
    public async Task Management_routes_enforce_authenticated_role_access(string? role, int expectedStatus)
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync();
        Guid? actor = role == null ? null : Guid.NewGuid();

        using HttpResponseMessage response = await app.SendAsync(
            HttpMethod.Get, "/api/orders/management", actor, role: role);

        Assert.Equal(expectedStatus, (int)response.StatusCode);
        if (role == null)
        {
            using HttpResponseMessage customer = await app.SendAsync(HttpMethod.Get, "/api/orders/my");
            using HttpResponseMessage create = await app.SendAsync(HttpMethod.Post, "/api/orders", body: CreateBody());
            Assert.Equal(HttpStatusCode.Unauthorized, customer.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, create.StatusCode);
            Assert.Equal(0, app.Mocks.ReserveCalls);
        }
    }

    [Fact]
    public async Task Create_uses_the_authenticated_actor_and_server_values_even_when_body_contains_spoofed_fields()
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync();
        object request = new
        {
            items = new List<object> { new { productId = OrderingCheckoutMockData.ProductId, quantity = 1 } },
            addressId = OrderingCheckoutMockData.AddressId,
            transactionMethodId = OrderingCheckoutMockData.CashMethodId,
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
    public async Task Preview_is_read_only_and_create_reprices_then_preserves_snapshots_and_the_rest_of_the_cart()
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync();
        object request = new
        {
            items = new List<object>
            {
                new { productId = OrderingCheckoutMockData.ProductId, quantity = 1 },
                new { productId = OrderingCheckoutMockData.ProductId, quantity = 1 }
            },
            addressId = OrderingCheckoutMockData.AddressId,
            transactionMethodId = OrderingCheckoutMockData.CashMethodId,
            voucherCode = "SAVE10"
        };
        using HttpResponseMessage preview = await app.SendAsync(
            HttpMethod.Post, "/api/orders/checkout/preview", OrderingCheckoutMockData.CustomerId, request);
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        JsonElement previewData = await DataAsync(preview);
        Assert.Equal(210_000, previewData.GetProperty("totalAmount").GetInt64());
        Assert.Single(previewData.GetProperty("items").EnumerateArray());
        Assert.Equal(0, app.Mocks.ReserveCalls);
        Assert.Equal(0, app.Mocks.VoucherUseCalls);
        Assert.Equal(0, app.Mocks.CartUpdateCalls);
        Assert.Equal(0, await app.WithDatabaseAsync(db => db.Orders.CountAsync()));

        app.Mocks.Products[OrderingCheckoutMockData.ProductId] = new OrderingProduct(
            OrderingCheckoutMockData.ProductId, 150_000, "ACTIVE");
        OrderingShippingQuote currentAddress = app.Mocks.Addresses[OrderingCheckoutMockData.AddressId];
        app.Mocks.Addresses[OrderingCheckoutMockData.AddressId] = currentAddress with
        {
            AddressSnapshot = "Địa chỉ mới tại thời điểm tạo đơn"
        };
        using HttpResponseMessage created = await app.SendAsync(
            HttpMethod.Post, "/api/orders", OrderingCheckoutMockData.CustomerId, request);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        JsonElement createdData = await DataAsync(created);
        Guid id = createdData.GetProperty("orderId").GetGuid();
        Assert.Equal(300_000, createdData.GetProperty("totalAmount").GetInt64());
        Assert.Equal(150_000, Assert.Single(createdData.GetProperty("items").EnumerateArray()).GetProperty("price").GetInt64());
        Assert.Equal(3, app.Mocks.CartQuantities[(OrderingCheckoutMockData.CustomerId, OrderingCheckoutMockData.ProductId)]);
        Assert.Equal(3, app.Mocks.CartQuantities[(OrderingCheckoutMockData.CustomerId, OrderingCheckoutMockData.SecondProductId)]);
        Assert.Equal(1, app.Mocks.CartQuantities[(OrderingCheckoutMockData.CustomerId, OrderingCheckoutMockData.InactiveProductId)]);
        Assert.Equal(2, Assert.Single(app.Mocks.Reservations[id]).Quantity);
        Assert.Single(app.Mocks.VoucherUses);

        app.Mocks.Products[OrderingCheckoutMockData.ProductId] = new OrderingProduct(
            OrderingCheckoutMockData.ProductId, 999_999, "INACTIVE");
        app.Mocks.Addresses[OrderingCheckoutMockData.AddressId] = currentAddress with
        {
            AddressSnapshot = "Địa chỉ hiện tại sau khi mua"
        };
        using HttpResponseMessage detail = await app.SendAsync(
            HttpMethod.Get, $"/api/orders/my/{id}", OrderingCheckoutMockData.CustomerId);
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        JsonElement detailData = await DataAsync(detail);
        Assert.Equal("Địa chỉ mới tại thời điểm tạo đơn", detailData.GetProperty("shippingAddressSnapshot").GetString());
        Assert.Equal(150_000, Assert.Single(detailData.GetProperty("items").EnumerateArray()).GetProperty("price").GetInt64());
    }

    [Theory]
    [InlineData("PENDING", false)]
    [InlineData("APPROVED", false)]
    [InlineData("SHIPPING", true)]
    [InlineData("DELIVERED", true)]
    [InlineData("CANCELLED", false)]
    public async Task Http_detail_enforces_serial_policy_and_ownership(string state, bool visibleToCustomer)
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync();
        Guid actor = Guid.NewGuid();
        Guid id = await SeedOrderAsync(app, actor, Enum.Parse<OrderStatus>(state),
            DateTimeOffset.UtcNow, serials: new List<string> { "SERIAL-A", "SERIAL-B" });

        using HttpResponseMessage customer = await app.SendAsync(HttpMethod.Get, $"/api/orders/my/{id}", actor);
        Assert.Equal(HttpStatusCode.OK, customer.StatusCode);
        JsonElement customerData = await DataAsync(customer);
        JsonElement customerSerials = Assert.Single(customerData.GetProperty("items").EnumerateArray()).GetProperty("serialNumbers");
        Assert.Equal(visibleToCustomer ? 2 : 0, customerSerials.GetArrayLength());

        using HttpResponseMessage foreign = await app.SendAsync(HttpMethod.Get, $"/api/orders/my/{id}", Guid.NewGuid());
        Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode);
        Assert.DoesNotContain("SERIAL-A", await foreign.Content.ReadAsStringAsync());

        using HttpResponseMessage management = await app.SendAsync(
            HttpMethod.Get, $"/api/orders/management/{id}", Guid.NewGuid(), role: "Staff");
        Assert.Equal(HttpStatusCode.OK, management.StatusCode);
        JsonElement managementData = await DataAsync(management);
        Assert.Equal(2, Assert.Single(managementData.GetProperty("items").EnumerateArray())
            .GetProperty("serialNumbers").GetArrayLength());
    }

    [Fact]
    public async Task Http_lists_filter_before_count_and_paginate_with_a_stable_order()
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync();
        Guid actor = Guid.NewGuid();
        DateTimeOffset createdAt = new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
        Guid first = Guid.Parse("51000000-0000-0000-0000-000000000001");
        Guid second = Guid.Parse("51000000-0000-0000-0000-000000000002");
        await SeedOrderAsync(app, actor, OrderStatus.PENDING, createdAt, first);
        await SeedOrderAsync(app, actor, OrderStatus.PENDING, createdAt, second);
        await SeedOrderAsync(app, actor, OrderStatus.DELIVERED, createdAt.AddDays(1));
        await SeedOrderAsync(app, Guid.NewGuid(), OrderStatus.PENDING, createdAt.AddDays(2));

        using HttpResponseMessage pageOne = await app.SendAsync(HttpMethod.Get,
            "/api/orders/my?status=PENDING&pageNumber=1&pageSize=1", actor);
        using HttpResponseMessage pageTwo = await app.SendAsync(HttpMethod.Get,
            "/api/orders/my?status=PENDING&pageNumber=2&pageSize=1", actor);
        Assert.Equal(HttpStatusCode.OK, pageOne.StatusCode);
        Assert.Equal(HttpStatusCode.OK, pageTwo.StatusCode);
        JsonElement one = await DataAsync(pageOne);
        JsonElement two = await DataAsync(pageTwo);
        Assert.Equal(2, one.GetProperty("totalCount").GetInt32());
        Assert.Equal(2, two.GetProperty("totalCount").GetInt32());
        Assert.Equal(second, Assert.Single(one.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid());
        Assert.Equal(first, Assert.Single(two.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid());
        Assert.DoesNotContain("serial", await pageOne.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);

        string timestamp = Uri.EscapeDataString(createdAt.ToString("O"));
        string managementPath = $"/api/orders/management?customerId={actor}&status=PENDING&from={timestamp}&to={timestamp}";
        using HttpResponseMessage management = await app.SendAsync(HttpMethod.Get, managementPath, Guid.NewGuid(), role: "Business Admin");
        Assert.Equal(HttpStatusCode.OK, management.StatusCode);
        JsonElement managementData = await DataAsync(management);
        Assert.Equal(2, managementData.GetProperty("totalCount").GetInt32());
        using HttpResponseMessage byId = await app.SendAsync(HttpMethod.Get,
            $"/api/orders/management?orderId={second}", Guid.NewGuid(), role: "Technical Admin");
        Assert.Equal(1, (await DataAsync(byId)).GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Invalid_inputs_fail_in_validation_before_any_checkout_side_effect()
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync();
        using HttpResponseMessage invalidQuantity = await app.SendAsync(
            HttpMethod.Post, "/api/orders", OrderingCheckoutMockData.CustomerId, CreateBody(quantity: 0));
        using HttpResponseMessage invalidStatus = await app.SendAsync(
            HttpMethod.Get, "/api/orders/my?status=0", OrderingCheckoutMockData.CustomerId);
        Assert.Equal(HttpStatusCode.BadRequest, invalidQuantity.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidStatus.StatusCode);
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
            transactionMethodId = OrderingCheckoutMockData.CashMethodId,
            voucherCode
        };
    }

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        using JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("data").Clone();
    }

    private static Task<Guid> SeedOrderAsync(OrderingHttpTestApp app, Guid actor, OrderStatus status,
        DateTimeOffset createdAt, Guid? orderId = null, List<string>? serials = null)
    {
        return app.WithDatabaseAsync(async db =>
        {
            Guid id = orderId ?? Guid.NewGuid();
            Guid productId = Guid.NewGuid();
            List<OrderItemUnitDbModel> units = new List<OrderItemUnitDbModel>();
            if (serials != null)
            {
                foreach (string serial in serials)
                {
                    units.Add(new OrderItemUnitDbModel
                    {
                        OrderId = id, ProductId = productId, SerialNumber = serial,
                        Status = OrderItemStatus.SOLD, IsActive = status != OrderStatus.CANCELLED
                    });
                }
            }

            db.Orders.Add(new OrderDbModel
            {
                Id = id, UserId = actor, Status = status, TotalProductAmount = 400_000,
                ShippingFee = 30_000, DiscountAmount = 10_000, TotalAmount = 420_000,
                ShippingAddressSnapshot = "Địa chỉ lúc mua", CreatedAt = createdAt,
                Items = new List<OrderItemDbModel>
                {
                    new OrderItemDbModel { OrderId = id, ProductId = productId, Price = 200_000, Quantity = 2, Units = units }
                }
            });
            await db.SaveChangesAsync();
            return id;
        });
    }
}

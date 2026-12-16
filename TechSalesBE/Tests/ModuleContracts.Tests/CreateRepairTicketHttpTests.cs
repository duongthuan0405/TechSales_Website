using System.Net;
using System.Text.Json;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Domain.Exceptions;
using AfterSaleModule.Domain.ValueObjects;
using AfterSaleModule.Infrastructure.Persistence;
using InventoryModule.Domain.Enums;
using InventoryModule.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using OrderingModule.Domain.Enums;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class CreateRepairTicketHttpTests
{
    internal const string Endpoint = "/api/after-sale/repairs";

    [Fact]
    public async Task Staff_creates_one_checking_item_and_trims_contact_values()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        RepairTicketHttpData data = await RepairTicketHttpData.SeedAsync(app, 1);

        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, Endpoint, data.Request());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement ticket = json.RootElement.GetProperty("data");
        Assert.Equal(data.CustomerId, ticket.GetProperty("customerId").GetGuid());
        Assert.Equal("Người mang máy", ticket.GetProperty("contactName").GetString());
        Assert.Equal("0901234567", ticket.GetProperty("contactPhone").GetString());
        Assert.Equal("Gọi trước", ticket.GetProperty("contactNote").GetString());
        Assert.Equal("CHECKING", ticket.GetProperty("status").GetString());
        JsonElement item = Assert.Single(ticket.GetProperty("items").EnumerateArray().ToArray());
        Assert.Equal(data.OrderIds[0], item.GetProperty("orderId").GetGuid());
        Assert.Equal("CHECKING", item.GetProperty("status").GetString());
        Assert.Equal(data.Keys[0].SerialNumber, item.GetProperty("serialNumber").GetString());
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            Assert.Equal(1, await db.RepairTickets.CountAsync());
            Assert.Equal(1, await db.RepairTicketItems.CountAsync());
            var stored = await db.RepairTicketItems.SingleAsync();
            Assert.Equal(RepairTicketItemStatus.CHECKING, stored.Status);
            Assert.Null(stored.RepairType);
            Assert.Null(stored.CheckingResult);
            Assert.Null(stored.SolutionDescription);
            Assert.Null(stored.TotalAmount);
            Assert.Null(stored.CustomerApprovedAt);
            Assert.Null(stored.DeliveredToCustomerAt);
        });
    }

    [Fact]
    public async Task Multiple_items_for_same_customer_from_different_orders_share_one_ticket()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        RepairTicketHttpData data = await RepairTicketHttpData.SeedAsync(app, 2);
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, Endpoint, data.Request());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement items = json.RootElement.GetProperty("data").GetProperty("items");
        Assert.Equal(2, items.GetArrayLength());
        Guid[] expectedOrderIds = data.OrderIds.OrderBy(id => id).ToArray();
        Guid[] actualOrderIds = items.EnumerateArray().Select(item => item.GetProperty("orderId").GetGuid())
            .OrderBy(id => id).ToArray();
        Assert.Equal(expectedOrderIds, actualOrderIds);
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            Assert.Equal(1, await db.RepairTickets.CountAsync());
            Assert.Equal(2, await db.RepairTicketItems.CountAsync());
        });
    }

    [Fact]
    public async Task Items_resolved_to_different_customers_are_rejected_atomically()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        RepairTicketHttpData data = await RepairTicketHttpData.SeedAsync(app, 2, sameCustomer: false);
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, Endpoint, data.Request());
        await AssertDomainFailureAsync(response, DomainExceptionCode.RepairCustomerMismatch);
        await AssertNoRepairTicketAsync(app);
    }

    [Fact]
    public async Task Undelivered_sale_is_rejected()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        RepairTicketHttpData data = await RepairTicketHttpData.SeedAsync(app, 1, orderStatus: OrderStatus.SHIPPING);
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, Endpoint, data.Request());
        await AssertDomainFailureAsync(response, DomainExceptionCode.RepairUnitUnavailable);
        await AssertNoRepairTicketAsync(app);
    }

    [Fact]
    public async Task Product_unit_not_sold_is_rejected()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        RepairTicketHttpData data = await RepairTicketHttpData.SeedAsync(app, 1, unitStatus: ProductUnitStatus.DAMAGED);
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, Endpoint, data.Request());
        await AssertDomainFailureAsync(response, DomainExceptionCode.RepairUnitUnavailable);
        await AssertNoRepairTicketAsync(app);
    }

    [Theory]
    [InlineData("return")]
    [InlineData("repair")]
    [InlineData("cancelled-not-handed-back")]
    public async Task Unit_held_by_return_or_repair_is_rejected(string holdingType)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        RepairTicketHttpData data = await RepairTicketHttpData.SeedAsync(app, 1);
        if (holdingType == "return")
        {
            await app.AddReturnAsync(data.OrderIds[0], data.Keys[0].ProductId, data.Keys[0].SerialNumber,
                ReturnItemDecision.PENDING);
        }
        else
        {
            await app.AddRepairAsync(data.OrderIds[0], data.Keys[0].ProductId, data.Keys[0].SerialNumber,
                holdingType == "repair" ? RepairTicketItemStatus.CHECKING : RepairTicketItemStatus.CANCELLED, delivered: false);
        }
        int existingRepairTickets = await app.WithServiceAsync<AfterSaleDbContext, int>(async db => await db.RepairTickets.CountAsync());
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, Endpoint, data.Request());
        await AssertDomainFailureAsync(response, DomainExceptionCode.RepairUnitUnavailable);
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db => Assert.Equal(existingRepairTickets, await db.RepairTickets.CountAsync()));
    }

    [Fact]
    public async Task Duplicate_product_serial_in_request_is_rejected_before_persistence()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        RepairTicketHttpData data = await RepairTicketHttpData.SeedAsync(app, 1);
        Dictionary<string, object?> request = data.Request();
        var key = data.Keys[0];
        request["items"] = new[]
        {
            new { key.ProductId, key.SerialNumber, ProblemDescription = "Lỗi", ReceivedCondition = "Đã nhận" },
            new { key.ProductId, SerialNumber = " " + key.SerialNumber, ProblemDescription = "Lỗi khác", ReceivedCondition = "Đã nhận" }
        };
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, Endpoint, request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertNoRepairTicketAsync(app);
    }

    [Theory]
    [InlineData("contactName", "   ")]
    [InlineData("contactPhone", "")]
    [InlineData("serialNumber", "   ")]
    public async Task Required_contact_and_serial_values_are_validated(string field, string value)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        RepairTicketHttpData data = await RepairTicketHttpData.SeedAsync(app, 1);
        Dictionary<string, object?> request = data.Request();
        if (field == "serialNumber")
        {
            request["items"] = data.Keys.Select(key => new
            {
                key.ProductId, SerialNumber = value, ProblemDescription = "Lỗi", ReceivedCondition = "Đã nhận"
            }).ToList();
        }
        else
        {
            request[field] = value;
        }
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, Endpoint, request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertNoRepairTicketAsync(app);
    }

    [Fact]
    public async Task One_invalid_item_rolls_back_the_whole_ticket()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        RepairTicketHttpData data = await RepairTicketHttpData.SeedAsync(app, 2);
        Dictionary<string, object?> request = data.Request();
        request["items"] = data.Keys.Select((key, index) => new
        {
            key.ProductId,
            SerialNumber = index == 0 ? key.SerialNumber : "UNKNOWN-REPAIR-SERIAL",
            ProblemDescription = "Không lên nguồn",
            ReceivedCondition = "Vỏ có vết xước"
        }).ToList();
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, Endpoint, request);
        await AssertDomainFailureAsync(response, DomainExceptionCode.RepairUnitUnavailable);
        await AssertNoRepairTicketAsync(app);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Customer", HttpStatusCode.Forbidden)]
    public async Task Repair_intake_requires_staff_or_administrator(string? role, HttpStatusCode expected)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        RepairTicketHttpData data = await RepairTicketHttpData.SeedAsync(app, 1);
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, Endpoint, data.Request(), role);
        Assert.Equal(expected, response.StatusCode);
        await AssertNoRepairTicketAsync(app);
    }

    private static async Task AssertDomainFailureAsync(HttpResponseMessage response, string code)
    {
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(code, json.RootElement.GetProperty("code").GetString());
    }

    private static Task AssertNoRepairTicketAsync(AfterSaleLookupTestApp app)
    {
        return app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            Assert.Empty(await db.RepairTickets.ToListAsync());
            Assert.Empty(await db.RepairTicketItems.ToListAsync());
        });
    }
}

internal sealed record RepairTicketHttpData(Guid CustomerId, List<Guid> OrderIds,
    List<AfterSaleSerialKey> Keys)
{
    internal Dictionary<string, object?> Request() => new Dictionary<string, object?>
    {
        ["contactName"] = " Người mang máy ",
        ["contactPhone"] = " 0901234567 ",
        ["contactNote"] = " Gọi trước ",
        ["note"] = " Nhận tại quầy ",
        ["items"] = Keys.Select(key => new
        {
            key.ProductId,
            SerialNumber = " " + key.SerialNumber + " ",
            ProblemDescription = " Không lên nguồn ",
            ReceivedCondition = " Vỏ có vết xước "
        }).ToList()
    };

    internal static async Task<RepairTicketHttpData> SeedAsync(AfterSaleLookupTestApp app, int count,
        bool sameCustomer = true, OrderStatus orderStatus = OrderStatus.DELIVERED,
        ProductUnitStatus unitStatus = ProductUnitStatus.SOLD)
    {
        Guid customerId = Guid.NewGuid();
        List<Guid> orderIds = new List<Guid>();
        List<AfterSaleSerialKey> keys = new List<AfterSaleSerialKey>();
        for (int index = 0; index < count; index++)
        {
            Guid productId = Guid.NewGuid();
            Guid ownerId = sameCustomer ? customerId : Guid.NewGuid();
            string serial = $"REPAIR-{Guid.NewGuid():N}";
            Guid orderId = await app.AddSaleAsync(productId, serial, orderStatus, ownerId);
            await app.AddUnitAsync(productId, serial, unitStatus);
            orderIds.Add(orderId);
            keys.Add(new AfterSaleSerialKey(productId, serial));
        }
        return new RepairTicketHttpData(customerId, orderIds, keys);
    }
}

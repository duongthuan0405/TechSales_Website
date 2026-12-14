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

public sealed class CreateReturnTicketHttpTests
{
    internal const string Endpoint = "/api/after-sale/returns";

    [Theory]
    [InlineData("Staff")]
    [InlineData("Business Admin")]
    [InlineData("Technical Admin")]
    public async Task Staff_creates_one_atomic_ticket_for_the_resolved_order_and_owner(string role)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        ReturnTicketHttpData data = await ReturnTicketHttpData.SeedAsync(app);
        Guid actor = Guid.NewGuid();
        DateTimeOffset before = DateTimeOffset.UtcNow;
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, Endpoint, data.Request(), role, actor);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement ticket = json.RootElement.GetProperty("data");
        Guid ticketId = ticket.GetProperty("id").GetGuid();
        Assert.Equal(data.OrderId, ticket.GetProperty("orderId").GetGuid());
        Assert.Equal(data.CustomerId, ticket.GetProperty("customerId").GetGuid());
        Assert.Equal(actor, ticket.GetProperty("createdBy").GetGuid());
        Assert.Equal("Người đại diện", ticket.GetProperty("contactName").GetString());
        Assert.Equal("0901234567", ticket.GetProperty("contactPhone").GetString());
        Assert.Equal("Gọi trước", ticket.GetProperty("contactNote").GetString());
        Assert.Equal("CHECKING", ticket.GetProperty("status").GetString());
        Assert.InRange(ticket.GetProperty("createdAt").GetDateTimeOffset(), before, DateTimeOffset.UtcNow);
        Assert.Equal(2, ticket.GetProperty("items").GetArrayLength());
        Assert.Contains(ticketId.ToString(), response.Headers.Location!.ToString());
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            Assert.Equal(1, await db.ReturnTickets.CountAsync());
            Assert.Equal(2, await db.ReturnTicketItems.CountAsync());
            Assert.All(await db.ReturnTicketItems.ToListAsync(), item =>
            {
                Assert.Equal(ticketId, item.ReturnTicketId);
                Assert.Equal(ReturnItemDecision.PENDING, item.Decision);
                Assert.Null(item.RefundAmount);
                Assert.Null(item.StockDisposition);
                Assert.Null(item.InventoryProcessedAt);
                Assert.Null(item.ReturnedToCustomerAt);
            });
        });
        await app.WithDatabaseAsync<InventoryDbContext>(async db =>
        {
            Assert.All(await db.ProductUnits.ToListAsync(), unit => Assert.Equal(ProductUnitStatus.SOLD, unit.Status));
            Assert.Empty(await db.Invetorys.ToListAsync());
        });
    }

    [Fact]
    public async Task Client_cannot_set_owner_order_actor_price_state_or_timestamps()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        ReturnTicketHttpData data = await ReturnTicketHttpData.SeedAsync(app, 1);
        Dictionary<string, object?> request = data.Request();
        request["id"] = Guid.NewGuid();
        request["orderId"] = Guid.NewGuid();
        request["customerId"] = Guid.NewGuid();
        request["createdBy"] = Guid.NewGuid();
        request["status"] = "COMPLETED";
        request["createdAt"] = "2000-01-01T00:00:00Z";
        request["refundAmount"] = 9999999;
        request["items"] = data.Keys.Select(key => new
        {
            key.ProductId, key.SerialNumber, Decision = "ACCEPTED", RefundAmount = 9999999,
            StockDisposition = "IN_STOCK", InventoryProcessedAt = "2000-01-01T00:00:00Z"
        }).ToList();
        Guid actor = Guid.NewGuid();
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, Endpoint, request, actor: actor);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement ticket = json.RootElement.GetProperty("data");
        Assert.Equal(data.OrderId, ticket.GetProperty("orderId").GetGuid());
        Assert.Equal(data.CustomerId, ticket.GetProperty("customerId").GetGuid());
        Assert.Equal(actor, ticket.GetProperty("createdBy").GetGuid());
        Assert.Equal("CHECKING", ticket.GetProperty("status").GetString());
        Assert.Equal("PENDING", ticket.GetProperty("items")[0].GetProperty("decision").GetString());
        Assert.Equal(JsonValueKind.Null, ticket.GetProperty("items")[0].GetProperty("refundAmount").ValueKind);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Customer", HttpStatusCode.Forbidden)]
    public async Task Customers_and_anonymous_users_cannot_receive_goods(string? role, HttpStatusCode expected)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        ReturnTicketHttpData data = await ReturnTicketHttpData.SeedAsync(app);
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, Endpoint, data.Request(), role);
        Assert.Equal(expected, response.StatusCode);
        await AssertNoTicketAsync(app);
    }

    [Theory]
    [InlineData("contactName", null)]
    [InlineData("contactName", "   ")]
    [InlineData("contactPhone", "")]
    [InlineData("reasonDescription", "   ")]
    [InlineData("contactNote", "bad\0note")]
    [InlineData("items", null)]
    public async Task Required_fields_are_rejected_without_persisting_a_partial_ticket(string field, string? value)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        ReturnTicketHttpData data = await ReturnTicketHttpData.SeedAsync(app);
        Dictionary<string, object?> request = data.Request();
        request[field] = value;
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, Endpoint, request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertNoTicketAsync(app);
    }

    [Theory]
    [InlineData("empty")]
    [InlineData("null-item")]
    [InlineData("duplicate")]
    [InlineData("empty-product")]
    [InlineData("empty-serial")]
    [InlineData("nul-serial")]
    public async Task Invalid_item_lists_are_rejected_before_transaction(string kind)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        ReturnTicketHttpData data = await ReturnTicketHttpData.SeedAsync(app, 1);
        Dictionary<string, object?> request = data.Request();
        AfterSaleSerialKey key = data.Keys[0];
        request["items"] = kind switch
        {
            "empty" => Array.Empty<object>(),
            "null-item" => new object?[] { null },
            "duplicate" => new[] { new { key.ProductId, key.SerialNumber }, new { key.ProductId, SerialNumber = " " + key.SerialNumber } },
            "empty-product" => new[] { new { ProductId = Guid.Empty, key.SerialNumber } },
            "empty-serial" => new[] { new { key.ProductId, SerialNumber = " " } },
            _ => new[] { new { key.ProductId, SerialNumber = "bad\0serial" } }
        };
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, Endpoint, request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertNoTicketAsync(app);
    }

    [Theory]
    [InlineData("contactName", 151)]
    [InlineData("contactPhone", 31)]
    public async Task Contact_lengths_are_validated(string field, int length)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        ReturnTicketHttpData data = await ReturnTicketHttpData.SeedAsync(app);
        Dictionary<string, object?> request = data.Request();
        request[field] = new string('X', length);
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, Endpoint, request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertNoTicketAsync(app);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Different_orders_cannot_be_combined_even_for_the_same_owner(bool sameOwner)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        ReturnTicketHttpData first = await ReturnTicketHttpData.SeedAsync(app, 1);
        ReturnTicketHttpData second = await ReturnTicketHttpData.SeedAsync(app, 1, sameOwner ? first.CustomerId : Guid.NewGuid());
        Dictionary<string, object?> request = first.Request();
        request["items"] = first.Keys.Concat(second.Keys).Select(key => new { key.ProductId, key.SerialNumber }).ToList();
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, Endpoint, request);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(DomainExceptionCode.ReturnOrderMismatch, json.RootElement.GetProperty("code").GetString());
        await AssertNoTicketAsync(app);
    }

    [Fact]
    public async Task Stale_lookup_cannot_receive_a_unit_which_is_no_longer_sold()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        ReturnTicketHttpData data = await ReturnTicketHttpData.SeedAsync(app, 1);
        using HttpResponseMessage lookup = await app.GetAsync("serialNumber=" + data.Keys[0].SerialNumber);
        Assert.Equal(HttpStatusCode.OK, lookup.StatusCode);
        await app.WithDatabaseAsync<InventoryDbContext>(async db =>
        {
            (await db.ProductUnits.SingleAsync()).Status = ProductUnitStatus.DAMAGED;
            await db.SaveChangesAsync();
        });
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, Endpoint, data.Request());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        await AssertNoTicketAsync(app);
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("not-delivered")]
    [InlineData("return-held")]
    [InlineData("repair-cancelled-not-delivered")]
    [InlineData("already-returned")]
    public async Task One_ineligible_unit_prevents_receiving_the_entire_list(string kind)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        OrderStatus orderStatus = kind == "not-delivered" ? OrderStatus.SHIPPING : OrderStatus.DELIVERED;
        ReturnTicketHttpData data = await ReturnTicketHttpData.SeedAsync(app, 2, status: orderStatus);
        AfterSaleSerialKey last = data.Keys[1];
        int existingTickets = 0;
        if (kind == "return-held" || kind == "already-returned")
        {
            await app.AddReturnAsync(data.OrderId, last.ProductId, last.SerialNumber,
                kind == "already-returned" ? ReturnItemDecision.ACCEPTED : ReturnItemDecision.PENDING,
                processed: kind == "already-returned");
            existingTickets = 1;
        }
        if (kind == "repair-cancelled-not-delivered")
        {
            await app.AddRepairAsync(data.OrderId, last.ProductId, last.SerialNumber, RepairTicketItemStatus.CANCELLED, false);
        }
        Dictionary<string, object?> request = data.Request();
        if (kind == "unknown")
        {
            request["items"] = data.Keys.Select((key, index) => new
            {
                key.ProductId, SerialNumber = index == 1 ? "UNKNOWN" : key.SerialNumber
            }).ToList();
        }
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, Endpoint, request);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db => Assert.Equal(existingTickets, await db.ReturnTickets.CountAsync()));
    }

    [Fact]
    public async Task Failure_after_sql_writes_rolls_back_header_and_items_and_releases_intake_for_retry()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        ReturnTicketHttpData data = await ReturnTicketHttpData.SeedAsync(app);
        app.SaveFailure.FailAfterSave = true;
        using HttpResponseMessage failure = await app.SendAsync(HttpMethod.Post, Endpoint, data.Request());
        Assert.Equal(HttpStatusCode.InternalServerError, failure.StatusCode);
        Assert.DoesNotContain("Simulated failure", await failure.Content.ReadAsStringAsync());
        await AssertNoTicketAsync(app);
        app.SaveFailure.FailAfterSave = false;
        using HttpResponseMessage retry = await app.SendAsync(HttpMethod.Post, Endpoint, data.Request());
        Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
    }

    [Fact]
    public async Task Repeated_intake_does_not_receive_the_same_serial_twice()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        ReturnTicketHttpData data = await ReturnTicketHttpData.SeedAsync(app);
        using HttpResponseMessage first = await app.SendAsync(HttpMethod.Post, Endpoint, data.Request());
        using HttpResponseMessage second = await app.SendAsync(HttpMethod.Post, Endpoint, data.Request());
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, second.StatusCode);
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db => Assert.Equal(1, await db.ReturnTickets.CountAsync()));
    }

    private static Task AssertNoTicketAsync(AfterSaleLookupTestApp app)
    {
        return app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            Assert.Equal(0, await db.ReturnTickets.CountAsync());
            Assert.Equal(0, await db.ReturnTicketItems.CountAsync());
        });
    }
}

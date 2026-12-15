using System.Net;
using System.Text.Json;
using AfterSaleModule.Application.Repositories;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Domain.Exceptions;
using AfterSaleModule.Infrastructure.Persistence;
using InventoryModule.Domain.Enums;
using InventoryModule.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using OrderingModule.Domain.Enums;
using OrderingModule.Infrastructure.Persistence;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class ReviewReturnTicketHttpTests
{
    [Theory]
    [InlineData("Staff")]
    [InlineData("Business Admin")]
    [InlineData("Technical Admin")]
    public async Task Management_reviews_all_items_with_server_prices_and_without_stock_or_money_side_effects(string role)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        ReturnTicketHttpData data = await ReturnTicketHttpData.SeedAsync(app);
        await SetPriceAsync(app, data.OrderId, 1000000, 200000, 200000, 30000);
        JsonElement created = await CreateAsync(app, data);
        Guid actor = Guid.NewGuid();
        List<Dictionary<string, object?>> items = Items(created);
        items[1]["decision"] = "REJECTED";
        items[1]["checkingDescription"] = " Không đủ điều kiện nhận trả ";
        items[1]["stockDisposition"] = null;
        items[0]["refundAmount"] = 999999999;
        DateTimeOffset before = DateTimeOffset.UtcNow;
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Put, Path(created), new
        {
            Items = items, ReviewedBy = Guid.NewGuid(), ReviewedAt = "2000-01-01T00:00:00Z", Status = "COMPLETED"
        }, role, actor);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        JsonElement reviewed = await DataAsync(response);
        Assert.Equal("PROCESSING", reviewed.GetProperty("status").GetString());
        Assert.Equal(actor, reviewed.GetProperty("reviewedBy").GetGuid());
        Assert.InRange(reviewed.GetProperty("reviewedAt").GetDateTimeOffset(), before, DateTimeOffset.UtcNow);
        Assert.Equal(900000, reviewed.GetProperty("approvedRefundAmount").GetInt64());
        Assert.Equal(900000, reviewed.GetProperty("items")[0].GetProperty("refundAmount").GetInt64());
        Assert.Equal(0, reviewed.GetProperty("items")[1].GetProperty("refundAmount").GetInt64());
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            var stored = await db.ReturnTickets.Include(ticket => ticket.Items).SingleAsync();
            Assert.Equal(ReturnTicketStatus.PROCESSING, stored.Status);
            Assert.Null(stored.CompletedAt);
            Assert.Equal("Không đủ điều kiện nhận trả", stored.Items.Single(item => item.Decision == ReturnItemDecision.REJECTED).CheckingDescription);
            Assert.All(stored.Items, item => { Assert.Null(item.InventoryProcessedAt); Assert.Null(item.ReturnedToCustomerAt); });
        });
        await app.WithDatabaseAsync<InventoryDbContext>(async db =>
        {
            Assert.All(await db.ProductUnits.ToListAsync(), unit => Assert.Equal(ProductUnitStatus.SOLD, unit.Status));
            Assert.Empty(await db.Invetorys.ToListAsync());
        });
        using HttpResponseMessage detail = await app.SendAsync(HttpMethod.Get,
            "/api/after-sale/returns/management/" + created.GetProperty("id").GetGuid());
        JsonElement persisted = await DataAsync(detail);
        Assert.False(persisted.GetProperty("readyForRefund").GetBoolean());
        Assert.Equal(900000, persisted.GetProperty("approvedRefundAmount").GetInt64());
    }

    [Fact]
    public async Task Partial_return_uses_all_original_serials_even_if_another_serial_is_already_inactive()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        ReturnTicketHttpData data = await ReturnTicketHttpData.SeedAsync(app);
        await SetPriceAsync(app, data.OrderId, 100, 1, 1, 20);
        JsonElement created = await CreateAsync(app, data, take: 1);
        await app.WithDatabaseAsync<OrderingDbContext>(async db =>
        {
            var other = await db.OrderItemUnits.SingleAsync(unit => unit.SerialNumber == data.Keys[1].SerialNumber);
            other.IsActive = false;
            await db.SaveChangesAsync();
        });
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Put, Path(created), new { Items = Items(created) });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(100, (await DataAsync(response)).GetProperty("approvedRefundAmount").GetInt64());
    }

    [Fact]
    public async Task Retry_preserves_price_and_audit_without_reading_original_order_and_changed_terms_conflict()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        ReturnTicketHttpData data = await ReturnTicketHttpData.SeedAsync(app, 1);
        JsonElement created = await CreateAsync(app, data);
        List<Dictionary<string, object?>> items = Items(created);
        using HttpResponseMessage first = await app.SendAsync(HttpMethod.Put, Path(created), new { Items = items });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        JsonElement saved = await DataAsync(first);
        await app.WithDatabaseAsync<OrderingDbContext>(async db =>
        {
            await db.OrderItemUnits.ExecuteDeleteAsync();
            await db.OrderItems.ExecuteDeleteAsync();
            db.Orders.Remove(await db.Orders.SingleAsync());
            await db.SaveChangesAsync();
        });
        using HttpResponseMessage retry = await app.SendAsync(HttpMethod.Put, Path(created), new { Items = items }, actor: Guid.NewGuid());
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Equal(saved.GetRawText(), (await DataAsync(retry)).GetRawText());
        items[0]["stockDisposition"] = "DAMAGED";
        using HttpResponseMessage conflict = await app.SendAsync(HttpMethod.Put, Path(created), new { Items = items });
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        items[0]["decision"] = "REJECTED";
        items[0]["stockDisposition"] = null;
        items[0]["checkingDescription"] = "Từ chối sau duyệt";
        using HttpResponseMessage changedDecision = await app.SendAsync(HttpMethod.Put, Path(created), new { Items = items });
        Assert.Equal(HttpStatusCode.Conflict, changedDecision.StatusCode);
    }

    [Fact]
    public async Task All_rejected_needs_no_price_snapshot_and_stays_processing_with_zero_amount()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        ReturnTicketHttpData data = await ReturnTicketHttpData.SeedAsync(app, 1);
        JsonElement created = await CreateAsync(app, data);
        await app.WithDatabaseAsync<OrderingDbContext>(async db =>
        {
            await db.OrderItemUnits.ExecuteDeleteAsync();
            await db.OrderItems.ExecuteDeleteAsync();
            db.Orders.Remove(await db.Orders.SingleAsync());
            await db.SaveChangesAsync();
        });
        List<Dictionary<string, object?>> items = Items(created);
        items[0]["decision"] = "REJECTED";
        items[0]["stockDisposition"] = null;
        items[0]["checkingDescription"] = "Máy bị hư do người dùng";
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Put, Path(created), new { Items = items });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        JsonElement reviewed = await DataAsync(response);
        Assert.Equal(0, reviewed.GetProperty("approvedRefundAmount").GetInt64());
        Assert.Equal("PROCESSING", reviewed.GetProperty("status").GetString());
    }

    [Theory]
    [InlineData("missing-discount")]
    [InlineData("missing-serial")]
    [InlineData("missing-order")]
    [InlineData("wrong-owner")]
    public async Task Missing_purchase_data_fails_atomically(string scenario)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        ReturnTicketHttpData data = await ReturnTicketHttpData.SeedAsync(app);
        JsonElement created = await CreateAsync(app, data);
        await app.WithDatabaseAsync<OrderingDbContext>(async db =>
        {
            var order = await db.Orders.SingleAsync();
            if (scenario == "missing-discount") { order.DiscountAmount = 1; order.TotalAmount--; }
            if (scenario == "missing-serial") { db.OrderItemUnits.Remove(await db.OrderItemUnits.FirstAsync()); }
            if (scenario == "missing-order")
            {
                await db.OrderItemUnits.ExecuteDeleteAsync();
                await db.OrderItems.ExecuteDeleteAsync();
                db.Orders.Remove(order);
            }
            if (scenario == "wrong-owner") { order.UserId = Guid.NewGuid(); }
            await db.SaveChangesAsync();
        });
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Put, Path(created), new { Items = Items(created) });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Contains(DomainExceptionCode.ReturnPricingUnavailable, await response.Content.ReadAsStringAsync());
        await AssertCheckingAsync(app);
    }

    [Theory]
    [InlineData("missing-item")]
    [InlineData("duplicate-item")]
    [InlineData("foreign-item")]
    [InlineData("pending")]
    [InlineData("numeric-enum")]
    [InlineData("missing-disposition")]
    [InlineData("invalid-disposition")]
    [InlineData("rejected-disposition")]
    [InlineData("rejected-no-reason")]
    [InlineData("null-item")]
    public async Task Invalid_reviews_never_partially_save(string scenario)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        ReturnTicketHttpData data = await ReturnTicketHttpData.SeedAsync(app);
        JsonElement created = await CreateAsync(app, data);
        List<Dictionary<string, object?>> items = Items(created);
        switch (scenario)
        {
            case "missing-item": items.RemoveAt(0); break;
            case "duplicate-item": items[1] = items[0]; break;
            case "foreign-item": items[0]["itemId"] = Guid.NewGuid(); break;
            case "pending": items[0]["decision"] = "PENDING"; break;
            case "numeric-enum": items[0]["decision"] = "1"; break;
            case "missing-disposition": items[0]["stockDisposition"] = null; break;
            case "invalid-disposition": items[0]["stockDisposition"] = "SOLD"; break;
            case "rejected-disposition": items[0]["decision"] = "REJECTED"; break;
            case "rejected-no-reason": items[0]["decision"] = "REJECTED"; items[0]["stockDisposition"] = null; items[0]["checkingDescription"] = " "; break;
            case "null-item": items[0] = null!; break;
        }
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Put, Path(created), new { Items = items });
        Assert.Contains(response.StatusCode, new[] { HttpStatusCode.BadRequest, HttpStatusCode.UnprocessableEntity });
        await AssertCheckingAsync(app);
    }

    [Fact]
    public async Task Failure_after_sql_update_rolls_back_header_items_and_allows_retry()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        ReturnTicketHttpData data = await ReturnTicketHttpData.SeedAsync(app);
        JsonElement created = await CreateAsync(app, data);
        app.SaveFailure.FailAfterSave = true;
        using HttpResponseMessage failure = await app.SendAsync(HttpMethod.Put, Path(created), new { Items = Items(created) });
        Assert.Equal(HttpStatusCode.InternalServerError, failure.StatusCode);
        await AssertCheckingAsync(app);
        app.SaveFailure.FailAfterSave = false;
        using HttpResponseMessage retry = await app.SendAsync(HttpMethod.Put, Path(created), new { Items = Items(created) });
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Customer", HttpStatusCode.Forbidden)]
    [InlineData("Staff", HttpStatusCode.NotFound)]
    public async Task Endpoint_checks_authentication_role_and_missing_ticket(string? role, HttpStatusCode expected)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Put,
            $"/api/after-sale/returns/management/{Guid.NewGuid()}/review", new
            {
                Items = new[] { new { ItemId = Guid.NewGuid(), Decision = "ACCEPTED", StockDisposition = "DAMAGED" } }
            }, role);
        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Review_repository_refuses_an_unlocked_write()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        JsonElement created = await CreateAsync(app, await ReturnTicketHttpData.SeedAsync(app, 1));
        await Assert.ThrowsAsync<InvalidOperationException>(() => app.WithServiceAsync<IReturnTicketRepository, bool>(async repository =>
        {
            var ticket = await repository.GetByIdAsync(created.GetProperty("id").GetGuid(), null, CancellationToken.None);
            await repository.SaveReviewAsync(ticket!, CancellationToken.None);
            return true;
        }));
    }

    private static string Path(JsonElement created) => $"/api/after-sale/returns/management/{created.GetProperty("id").GetGuid()}/review";

    private static List<Dictionary<string, object?>> Items(JsonElement created) => created.GetProperty("items").EnumerateArray()
        .Select(item => new Dictionary<string, object?>
        {
            ["itemId"] = item.GetProperty("id").GetGuid(), ["decision"] = "ACCEPTED",
            ["stockDisposition"] = "IN_STOCK", ["checkingDescription"] = " Kiểm tra thực tế "
        }).ToList();

    private static async Task<JsonElement> CreateAsync(AfterSaleLookupTestApp app, ReturnTicketHttpData data, int? take = null)
    {
        Dictionary<string, object?> request = data.Request();
        if (take.HasValue) { request["items"] = data.Keys.Take(take.Value).ToList(); }
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, CreateReturnTicketHttpTests.Endpoint, request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await DataAsync(response);
    }

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("data").Clone();
    }

    private static Task SetPriceAsync(AfterSaleLookupTestApp app, Guid orderId, long unitPrice, long discount, long? productDiscount, long shipping)
    {
        return app.WithDatabaseAsync<OrderingDbContext>(async db =>
        {
            var order = await db.Orders.Include(row => row.Items).SingleAsync(row => row.Id == orderId);
            foreach (var item in order.Items) { item.Price = unitPrice; }
            order.TotalProductAmount = order.Items.Sum(item => item.Price * item.Quantity);
            order.DiscountAmount = discount;
            order.ProductDiscountAmount = productDiscount;
            order.ShippingFee = shipping;
            order.TotalAmount = order.TotalProductAmount + shipping - discount;
            await db.SaveChangesAsync();
        });
    }

    private static Task AssertCheckingAsync(AfterSaleLookupTestApp app) => app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
    {
        var ticket = await db.ReturnTickets.Include(row => row.Items).SingleAsync();
        Assert.Equal(ReturnTicketStatus.CHECKING, ticket.Status);
        Assert.Null(ticket.ReviewedBy);
        Assert.Null(ticket.ReviewedAt);
        Assert.All(ticket.Items, item =>
        {
            Assert.Equal(ReturnItemDecision.PENDING, item.Decision);
            Assert.Null(item.RefundAmount);
            Assert.Null(item.StockDisposition);
        });
    });
}

using System.Net;
using System.Text.Json;
using AfterSaleModule.Contracts;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Infrastructure.Persistence;
using InventoryModule.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using OrderingModule.Infrastructure.Persistence;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class ReturnClosureHttpTests
{
    [Theory]
    [InlineData("Staff")]
    [InlineData("Business Admin")]
    [InlineData("Technical Admin")]
    public async Task Cancellation_persists_audit_keeps_history_and_releases_serial_for_new_intake(string role)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        ReturnTicketHttpData data = await ReturnTicketHttpData.SeedAsync(app);
        JsonElement ticket = await CreateAsync(app, data);
        Guid actor = Guid.NewGuid();
        using HttpResponseMessage cancelled = await app.SendAsync(HttpMethod.Post, Path(ticket) + "/cancel", new
        {
            CancellationReason = " Khách đổi ý ", AllItemsReturned = true, CancelledBy = Guid.NewGuid(), CancelledAt = "2000-01-01T00:00:00Z"
        }, role, actor);
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        JsonElement result = await DataAsync(cancelled);
        Assert.Equal("CANCELLED", result.GetProperty("status").GetString());
        Assert.Equal(actor, result.GetProperty("cancelledBy").GetGuid());
        Assert.Equal("Khách đổi ý", result.GetProperty("cancellationReason").GetString());
        Assert.All(result.GetProperty("items").EnumerateArray(), item => Assert.Equal(JsonValueKind.String, item.GetProperty("returnedToCustomerAt").ValueKind));
        using HttpResponseMessage replay = await app.SendAsync(HttpMethod.Post, Path(ticket) + "/cancel", new { CancellationReason = "Khách đổi ý", AllItemsReturned = true });
        Assert.Equal(await cancelled.Content.ReadAsStringAsync(), await replay.Content.ReadAsStringAsync());
        using HttpResponseMessage changed = await app.SendAsync(HttpMethod.Post, Path(ticket) + "/cancel", new { CancellationReason = "Lý do khác", AllItemsReturned = true });
        Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode);
        using HttpResponseMessage detail = await app.SendAsync(HttpMethod.Get, Path(ticket));
        JsonElement stored = await DataAsync(detail);
        Assert.Equal(actor, stored.GetProperty("cancelledBy").GetGuid());
        Assert.Equal(result.GetProperty("cancelledAt").GetString(), stored.GetProperty("cancelledAt").GetString());
        ReturnRefundSummary summary = (await SummaryAsync(app, ticket))!;
        Assert.False(summary.ReadyForRefund);
        Assert.Null(summary.ApprovedRefundAmount);
        Assert.Contains(summary.RemainingSteps, step => step.Code == "CANCELLED");
        using HttpResponseMessage newTicket = await app.SendAsync(HttpMethod.Post, "/api/after-sale/returns", data.Request());
        Assert.Equal(HttpStatusCode.Created, newTicket.StatusCode);
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            Assert.Equal(2, await db.ReturnTickets.CountAsync());
            Assert.Equal(4, await db.ReturnTicketItems.CountAsync());
        });
    }

    [Theory]
    [InlineData(false, "Khách đổi ý")]
    [InlineData(true, " ")]
    public async Task Cancellation_requires_reason_and_confirmation_of_physical_handover(bool confirmed, string reason)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        JsonElement ticket = await CreateAsync(app, await ReturnTicketHttpData.SeedAsync(app));
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, Path(ticket) + "/cancel", new { CancellationReason = reason, AllItemsReturned = confirmed });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertUncancelledAsync(app);
    }

    [Fact]
    public async Task Cancellation_failure_after_sql_rolls_back_header_and_items()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        JsonElement ticket = await CreateAsync(app, await ReturnTicketHttpData.SeedAsync(app));
        app.SaveFailure.FailAfterSave = true;
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, Path(ticket) + "/cancel", new { CancellationReason = "Khách đổi ý", AllItemsReturned = true });
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        await AssertUncancelledAsync(app);
    }

    [Fact]
    public async Task Entire_rejected_return_closes_only_after_every_handover_and_preserves_completion_on_retry()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        JsonElement ticket = await CreateAsync(app, await ReturnTicketHttpData.SeedAsync(app));
        await ReviewAsync(app, ticket, accepted: false);
        using HttpResponseMessage before = await app.SendAsync(HttpMethod.Post, Path(ticket) + "/complete");
        Assert.Equal("PROCESSING", (await DataAsync(before)).GetProperty("status").GetString());
        Guid first = ticket.GetProperty("items")[0].GetProperty("id").GetGuid();
        using HttpResponseMessage handover = await app.SendAsync(HttpMethod.Post, Path(ticket) + "/deliver-rejected", new { ItemIds = new[] { first } });
        Assert.Equal(HttpStatusCode.OK, handover.StatusCode);
        ReturnRefundSummary waiting = (await SummaryAsync(app, ticket))!;
        Assert.True(waiting.ReadyForRefund); // Rejected handover does not alter accepted-stock readiness.
        Assert.Equal(0, waiting.ApprovedRefundAmount);
        Assert.Single(waiting.RemainingSteps, step => step.Code == "HANDOVER_REQUIRED");
        using HttpResponseMessage partial = await app.SendAsync(HttpMethod.Post, Path(ticket) + "/complete");
        Assert.Equal("PROCESSING", (await DataAsync(partial)).GetProperty("status").GetString());
        Guid second = ticket.GetProperty("items")[1].GetProperty("id").GetGuid();
        using HttpResponseMessage last = await app.SendAsync(HttpMethod.Post, Path(ticket) + "/deliver-rejected", new { ItemIds = new[] { second } });
        Assert.Equal(HttpStatusCode.OK, last.StatusCode);
        using HttpResponseMessage completed = await app.SendAsync(HttpMethod.Post, Path(ticket) + "/complete");
        JsonElement result = await DataAsync(completed);
        Assert.Equal("COMPLETED", result.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.String, result.GetProperty("completedAt").ValueKind);
        Assert.Empty(result.GetProperty("remainingSteps").EnumerateArray());
        using HttpResponseMessage retry = await app.SendAsync(HttpMethod.Post, Path(ticket) + "/complete");
        Assert.Equal(await completed.Content.ReadAsStringAsync(), await retry.Content.ReadAsStringAsync());
        Assert.Empty((await SummaryAsync(app, ticket))!.RemainingSteps);
        await app.WithDatabaseAsync<InventoryDbContext>(async db => Assert.Empty(await db.Invetorys.ToListAsync()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Accepted_items_require_inventory_and_positive_amount_cannot_be_closed_by_client_flag(bool free)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        ReturnTicketHttpData data = await ReturnTicketHttpData.SeedAsync(app, 1);
        if (free)
        {
            await app.WithDatabaseAsync<OrderingDbContext>(async db =>
            {
                await db.OrderItems.ExecuteUpdateAsync(setters => setters.SetProperty(item => item.Price, 0));
                await db.Orders.ExecuteUpdateAsync(setters => setters.SetProperty(order => order.TotalAmount, 0).SetProperty(order => order.TotalProductAmount, 0));
            });
        }
        JsonElement ticket = await CreateAsync(app, data);
        Assert.Contains((await SummaryAsync(app, ticket))!.RemainingSteps, step => step.Code == "REVIEW_REQUIRED");
        await ReviewAsync(app, ticket, accepted: true);
        ReturnRefundSummary unprocessed = (await SummaryAsync(app, ticket))!;
        Assert.False(unprocessed.ReadyForRefund);
        Assert.Contains(unprocessed.RemainingSteps, step => step.Code == "INVENTORY_REQUIRED");
        using HttpResponseMessage before = await app.SendAsync(HttpMethod.Post, Path(ticket) + "/complete");
        Assert.Equal("PROCESSING", (await DataAsync(before)).GetProperty("status").GetString());
        using HttpResponseMessage cancel = await app.SendAsync(HttpMethod.Post, Path(ticket) + "/cancel", new { CancellationReason = "Đảo kết quả", AllItemsReturned = true });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, cancel.StatusCode);
        using HttpResponseMessage inventory = await app.SendAsync(HttpMethod.Post, Path(ticket) + "/inventory");
        Assert.Equal(HttpStatusCode.OK, inventory.StatusCode);
        app.WriteGuard.FailWrites = true;
        ReturnRefundSummary summary = (await SummaryAsync(app, ticket))!;
        app.WriteGuard.FailWrites = false;
        Assert.True(summary.ReadyForRefund);
        Assert.Equal(data.OrderId, summary.OrderId);
        Assert.Equal(data.CustomerId, summary.CustomerId);
        Assert.Equal(free ? 0 : 100000, summary.ApprovedRefundAmount);
        using HttpResponseMessage completed = await app.SendAsync(HttpMethod.Post, Path(ticket) + "/complete", new { Refunded = true, RefundStatus = "SUCCESS", ApprovedRefundAmount = 0 });
        JsonElement result = await DataAsync(completed);
        Assert.Equal(free ? "COMPLETED" : "PROCESSING", result.GetProperty("status").GetString());
        if (!free)
        {
            Assert.Equal(JsonValueKind.Null, result.GetProperty("completedAt").ValueKind);
            Assert.Contains(summary.RemainingSteps, step => step.Code == "REFUND_INTEGRATION_REQUIRED");
        }
    }

    [Fact]
    public async Task Completion_sql_failure_does_not_leave_completed_header()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        JsonElement ticket = await CreateAsync(app, await ReturnTicketHttpData.SeedAsync(app, 1));
        await ReviewAsync(app, ticket, accepted: false);
        using HttpResponseMessage handover = await app.SendAsync(HttpMethod.Post, Path(ticket) + "/deliver-rejected", new { ItemIds = new[] { ticket.GetProperty("items")[0].GetProperty("id").GetGuid() } });
        app.SaveFailure.FailAfterSave = true;
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, Path(ticket) + "/complete");
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            var stored = await db.ReturnTickets.SingleAsync();
            Assert.Equal(ReturnTicketStatus.PROCESSING, stored.Status);
            Assert.Null(stored.CompletedAt);
        });
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Customer", HttpStatusCode.Forbidden)]
    [InlineData("Staff", HttpStatusCode.NotFound)]
    [InlineData("Business Admin", HttpStatusCode.NotFound)]
    [InlineData("Technical Admin", HttpStatusCode.NotFound)]
    public async Task Closure_enforces_roles_and_missing_ticket(string? role, HttpStatusCode expected)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        string path = $"/api/after-sale/returns/management/{Guid.NewGuid()}";
        using HttpResponseMessage cancel = await app.SendAsync(HttpMethod.Post, path + "/cancel", new { CancellationReason = "Khách đổi ý", AllItemsReturned = true }, role);
        using HttpResponseMessage complete = await app.SendAsync(HttpMethod.Post, path + "/complete", role: role);
        Assert.Equal(expected, cancel.StatusCode);
        Assert.Equal(expected, complete.StatusCode);
        Assert.Null(await app.WithServiceAsync<IReturnRefundSummary, ReturnRefundSummary?>(query => query.GetAsync(Guid.NewGuid())));
    }

    private static async Task<JsonElement> CreateAsync(AfterSaleLookupTestApp app, ReturnTicketHttpData data)
    {
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, "/api/after-sale/returns", data.Request());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await DataAsync(response);
    }
    private static async Task ReviewAsync(AfterSaleLookupTestApp app, JsonElement ticket, bool accepted)
    {
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Put, Path(ticket) + "/review", new
        {
            Items = ticket.GetProperty("items").EnumerateArray().Select(item => new
            {
                ItemId = item.GetProperty("id").GetGuid(), Decision = accepted ? "ACCEPTED" : "REJECTED",
                CheckingDescription = "Đã kiểm tra", StockDisposition = accepted ? "DAMAGED" : null
            }).ToList()
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
    private static string Path(JsonElement ticket) => "/api/after-sale/returns/management/" + ticket.GetProperty("id").GetGuid();
    private static Task<ReturnRefundSummary?> SummaryAsync(AfterSaleLookupTestApp app, JsonElement ticket) =>
        app.WithServiceAsync<IReturnRefundSummary, ReturnRefundSummary?>(query => query.GetAsync(ticket.GetProperty("id").GetGuid()));
    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("data").Clone();
    }
    private static Task AssertUncancelledAsync(AfterSaleLookupTestApp app) => app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
    {
        var stored = await db.ReturnTickets.Include(row => row.Items).SingleAsync();
        Assert.Equal(ReturnTicketStatus.CHECKING, stored.Status);
        Assert.Null(stored.CancelledBy);
        Assert.Null(stored.CancelledAt);
        Assert.Null(stored.CancellationReason);
        Assert.All(stored.Items, item => Assert.Null(item.ReturnedToCustomerAt));
    });
}

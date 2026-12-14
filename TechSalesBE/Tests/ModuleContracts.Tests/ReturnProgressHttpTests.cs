using System.Net;
using System.Text.Json;
using AfterSaleModule.Infrastructure.Persistence;
using AfterSaleModule.Domain.Enums;
using InventoryModule.Infrastructure.Persistence;
using InventoryModule.Infrastructure.Persistence.Models;
using InventoryModule.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using InventoryPort = InventoryModule.Contracts.IReturnInventory;
using AfterSalePort = AfterSaleModule.Application.Ports.IReturnInventory;

namespace ModuleContracts.Tests;

public sealed class ReturnProgressHttpTests
{
    [Theory]
    [InlineData("empty")]
    [InlineData("duplicate")]
    [InlineData("foreign")]
    [InlineData("null")]
    public async Task Malformed_handover_selection_never_writes_progress(string scenario)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        JsonElement ticket = await PrepareAsync(app);
        Guid rejected = ticket.GetProperty("items")[2].GetProperty("id").GetGuid();
        List<Guid>? ids = scenario switch
        {
            "empty" => new List<Guid>(),
            "duplicate" => new List<Guid> { rejected, rejected },
            "foreign" => new List<Guid> { rejected, Guid.NewGuid() },
            _ => null
        };
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, Path(ticket) + "/deliver-rejected", new { ItemIds = ids });
        Assert.Contains(response.StatusCode, new[] { HttpStatusCode.BadRequest, HttpStatusCode.UnprocessableEntity });
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db => Assert.Equal(0, await db.ReturnTicketItems.CountAsync(item => item.ReturnedToCustomerAt != null)));
    }

    [Fact]
    public async Task Handover_sql_failure_rolls_back_its_timestamp()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        JsonElement ticket = await PrepareAsync(app);
        Guid rejected = ticket.GetProperty("items")[2].GetProperty("id").GetGuid();
        app.SaveFailure.FailAfterSave = true;
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, Path(ticket) + "/deliver-rejected", new { ItemIds = new[] { rejected } });
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db => Assert.Equal(0, await db.ReturnTicketItems.CountAsync(item => item.ReturnedToCustomerAt != null)));
    }

    [Fact]
    public async Task Provider_rejection_preserves_other_items_progress_and_only_missing_item_is_retried()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        JsonElement ticket = await PrepareAsync(app);
        string serial = ticket.GetProperty("items")[1].GetProperty("serialNumber").GetString()!;
        await app.WithDatabaseAsync<InventoryDbContext>(async db =>
        {
            await db.ProductUnits.Where(unit => unit.SerialNumber == serial).ExecuteUpdateAsync(setters => setters.SetProperty(unit => unit.Status, ProductUnitStatus.DAMAGED));
        });
        using HttpResponseMessage first = await app.SendAsync(HttpMethod.Post, Path(ticket) + "/inventory");
        Assert.Equal(1, (await DataAsync(first)).GetProperty("items").EnumerateArray().Count(item => item.GetProperty("errorCode").ValueKind == JsonValueKind.String));
        await AssertStockAsync(app, 1, 1);
        await app.WithDatabaseAsync<InventoryDbContext>(async db =>
        {
            await db.ProductUnits.Where(unit => unit.SerialNumber == serial).ExecuteUpdateAsync(setters => setters.SetProperty(unit => unit.Status, ProductUnitStatus.SOLD));
        });
        using HttpResponseMessage retry = await app.SendAsync(HttpMethod.Post, Path(ticket) + "/inventory");
        Assert.All((await DataAsync(retry)).GetProperty("items").EnumerateArray(), item => Assert.Equal(JsonValueKind.Null, item.GetProperty("errorCode").ValueKind));
        await AssertStockAsync(app, 1, 2);
    }

    [Fact]
    public async Task Checking_ticket_cannot_process_stock_or_deliver_items()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        ReturnTicketHttpData data = await ReturnTicketHttpData.SeedAsync(app, 1);
        using HttpResponseMessage created = await app.SendAsync(HttpMethod.Post, "/api/after-sale/returns", data.Request());
        JsonElement ticket = await DataAsync(created);
        using HttpResponseMessage stock = await app.SendAsync(HttpMethod.Post, Path(ticket) + "/inventory");
        using HttpResponseMessage handover = await app.SendAsync(HttpMethod.Post, Path(ticket) + "/deliver-rejected", new { ItemIds = new[] { ticket.GetProperty("items")[0].GetProperty("id").GetGuid() } });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, stock.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, handover.StatusCode);
        await AssertStockAsync(app, 0, 0);
    }

    [Fact]
    public async Task Lost_ack_is_replayed_without_double_stock_and_damaged_units_do_not_add_sellable_stock()
    {
        FailureControl control = new FailureControl();
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync(services =>
            services.AddScoped<AfterSalePort>(provider => new LossyInventory(provider.GetRequiredService<InventoryPort>(), control)));
        JsonElement ticket = await PrepareAsync(app);
        string path = Path(ticket);
        using HttpResponseMessage first = await app.SendAsync(HttpMethod.Post, path + "/inventory");
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        JsonElement progress = await DataAsync(first);
        Assert.Equal(2, progress.GetProperty("items").GetArrayLength());
        Assert.Equal(1, progress.GetProperty("items").EnumerateArray().Count(item => item.GetProperty("errorCode").ValueKind == JsonValueKind.String));
        await AssertStockAsync(app, 1, 2);
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            Assert.Equal(1, await db.ReturnTicketItems.CountAsync(item => item.InventoryProcessedAt != null));
            Assert.Equal(ReturnTicketStatus.PROCESSING, (await db.ReturnTickets.SingleAsync()).Status);
        });
        using HttpResponseMessage retry = await app.SendAsync(HttpMethod.Post, path + "/inventory");
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.All((await DataAsync(retry)).GetProperty("items").EnumerateArray(), item =>
        {
            Assert.Equal(JsonValueKind.Null, item.GetProperty("errorCode").ValueKind);
            Assert.Equal(JsonValueKind.String, item.GetProperty("inventoryProcessedAt").ValueKind);
        });
        await AssertStockAsync(app, 1, 2);
        using HttpResponseMessage repeat = await app.SendAsync(HttpMethod.Post, path + "/inventory");
        Assert.Equal(await retry.Content.ReadAsStringAsync(), await repeat.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task AfterSale_save_failure_preserves_provider_success_and_retry_only_repairs_progress()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        JsonElement ticket = await PrepareAsync(app);
        app.SaveFailure.FailAfterSave = true;
        using HttpResponseMessage failed = await app.SendAsync(HttpMethod.Post, Path(ticket) + "/inventory");
        Assert.Equal(HttpStatusCode.OK, failed.StatusCode);
        Assert.All((await DataAsync(failed)).GetProperty("items").EnumerateArray(), item => Assert.Equal(JsonValueKind.String, item.GetProperty("errorCode").ValueKind));
        await AssertStockAsync(app, 1, 2);
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db => Assert.Equal(0, await db.ReturnTicketItems.CountAsync(item => item.InventoryProcessedAt != null)));
        app.SaveFailure.FailAfterSave = false;
        using HttpResponseMessage retry = await app.SendAsync(HttpMethod.Post, Path(ticket) + "/inventory");
        Assert.All((await DataAsync(retry)).GetProperty("items").EnumerateArray(), item => Assert.Equal(JsonValueKind.String, item.GetProperty("inventoryProcessedAt").ValueKind));
        await AssertStockAsync(app, 1, 2);
    }

    [Fact]
    public async Task Handover_validates_entire_selection_and_preserves_previous_timestamps()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        JsonElement ticket = await PrepareAsync(app);
        Guid accepted = ticket.GetProperty("items")[0].GetProperty("id").GetGuid();
        Guid rejected = ticket.GetProperty("items")[2].GetProperty("id").GetGuid();
        using HttpResponseMessage invalid = await app.SendAsync(HttpMethod.Post, Path(ticket) + "/deliver-rejected", new { ItemIds = new[] { rejected, accepted } });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, invalid.StatusCode);
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db => Assert.Equal(0, await db.ReturnTicketItems.CountAsync(item => item.ReturnedToCustomerAt != null)));
        using HttpResponseMessage delivered = await app.SendAsync(HttpMethod.Post, Path(ticket) + "/deliver-rejected", new { ItemIds = new[] { rejected } });
        Assert.Equal(HttpStatusCode.OK, delivered.StatusCode);
        using HttpResponseMessage replay = await app.SendAsync(HttpMethod.Post, Path(ticket) + "/deliver-rejected", new { ItemIds = new[] { rejected } });
        Assert.Equal(await delivered.Content.ReadAsStringAsync(), await replay.Content.ReadAsStringAsync());
        await AssertStockAsync(app, 0, 0);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Customer", HttpStatusCode.Forbidden)]
    [InlineData("Staff", HttpStatusCode.NotFound)]
    [InlineData("Business Admin", HttpStatusCode.NotFound)]
    [InlineData("Technical Admin", HttpStatusCode.NotFound)]
    public async Task Progress_endpoints_enforce_role_and_ticket_existence(string? role, HttpStatusCode status)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        string path = $"/api/after-sale/returns/management/{Guid.NewGuid()}";
        using HttpResponseMessage inventory = await app.SendAsync(HttpMethod.Post, path + "/inventory", role: role);
        using HttpResponseMessage handover = await app.SendAsync(HttpMethod.Post, path + "/deliver-rejected", new { ItemIds = new[] { Guid.NewGuid() } }, role);
        Assert.Equal(status, inventory.StatusCode);
        Assert.Equal(status, handover.StatusCode);
    }

    [Fact]
    public async Task Inventory_failure_rolls_back_unit_quantity_and_receipt_together_and_conflicting_replay_is_rejected()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        Guid product = Guid.NewGuid();
        Guid operation = Guid.NewGuid();
        await app.AddUnitAsync(product, "FAILURE-UNIT");
        app.WriteGuard.FailWrites = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => app.WithServiceAsync<InventoryPort, InventoryModule.Contracts.ReturnInventoryReceipt>(
            port => port.ReceiveAsync(operation, product, "FAILURE-UNIT", "IN_STOCK")));
        await AssertStockAsync(app, 0, 0);
        app.WriteGuard.FailWrites = false;
        var first = await app.WithServiceAsync<InventoryPort, InventoryModule.Contracts.ReturnInventoryReceipt>(port => port.ReceiveAsync(operation, product, "FAILURE-UNIT", "IN_STOCK"));
        var replay = await app.WithServiceAsync<InventoryPort, InventoryModule.Contracts.ReturnInventoryReceipt>(port => port.ReceiveAsync(operation, product, "FAILURE-UNIT", "IN_STOCK"));
        Assert.Equal(first, replay);
        await Assert.ThrowsAsync<CommonModule.BusinessExceptions.BusinessException>(() => app.WithServiceAsync<InventoryPort, InventoryModule.Contracts.ReturnInventoryReceipt>(port => port.ReceiveAsync(operation, product, "FAILURE-UNIT", "DAMAGED")));
        await AssertStockAsync(app, 1, 1);
    }

    private static async Task<JsonElement> PrepareAsync(AfterSaleLookupTestApp app)
    {
        ReturnTicketHttpData data = await ReturnTicketHttpData.SeedAsync(app, 3);
        using HttpResponseMessage created = await app.SendAsync(HttpMethod.Post, "/api/after-sale/returns", data.Request());
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        JsonElement ticket = await DataAsync(created);
        var items = ticket.GetProperty("items").EnumerateArray().Select((item, index) => new
        {
            ItemId = item.GetProperty("id").GetGuid(), Decision = index == 2 ? "REJECTED" : "ACCEPTED",
            CheckingDescription = "Đã kiểm tra", StockDisposition = index == 2 ? null : index == 0 ? "IN_STOCK" : "DAMAGED"
        }).ToList();
        using HttpResponseMessage reviewed = await app.SendAsync(HttpMethod.Put, Path(ticket) + "/review", new { Items = items });
        Assert.Equal(HttpStatusCode.OK, reviewed.StatusCode);
        return ticket;
    }
    private static string Path(JsonElement ticket) => "/api/after-sale/returns/management/" + ticket.GetProperty("id").GetGuid();
    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("data").Clone();
    }
    private static Task AssertStockAsync(AfterSaleLookupTestApp app, int quantity, int operations) => app.WithDatabaseAsync<InventoryDbContext>(async db =>
    {
        Assert.Equal(quantity, await db.Invetorys.SumAsync(row => row.Quantity));
        Assert.Equal(operations, await db.Set<ReturnStockOperationDbModel>().CountAsync());
    });
    private sealed class FailureControl { internal bool LoseFirst = true; }
    private sealed class LossyInventory : AfterSalePort
    {
        private readonly InventoryPort _inventory;
        private readonly FailureControl _control;
        public LossyInventory(InventoryPort inventory, FailureControl control) { _inventory = inventory; _control = control; }
        public async Task<DateTimeOffset> ReceiveAsync(Guid operationId, Guid productId, string serial, string target, CancellationToken cancellationToken)
        {
            var receipt = await _inventory.ReceiveAsync(operationId, productId, serial, target, cancellationToken);
            if (_control.LoseFirst)
            {
                _control.LoseFirst = false;
                throw new IOException("Simulated lost acknowledgement after provider commit.");
            }
            return receipt.ProcessedAt;
        }
    }
}

using System.Net;
using System.Text.Json;
using AfterSaleModule.Domain.Constants;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Infrastructure.Persistence;
using InventoryModule.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using OrderingModule.Domain.Enums;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class AfterSaleSerialLookupHttpTests
{
    private const string Serial = "LOOKUP-SERIAL";

    private static async Task<JsonElement> LookupAsync(AfterSaleLookupTestApp app, string? query = null)
    {
        using HttpResponseMessage response = await app.GetAsync(query ?? "serialNumber=" + Serial);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("data").GetProperty("items").Clone();
    }

    [Theory]
    [InlineData("Staff")]
    [InlineData("Business Admin")]
    [InlineData("Technical Admin")]
    public async Task Authorized_staff_can_lookup_real_provider_data_without_writing(string role)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        Guid productId = Guid.NewGuid();
        Guid customerId = Guid.NewGuid();
        Guid orderId = await app.AddSaleAsync(productId, Serial, customerId: customerId);
        await app.AddUnitAsync(productId, Serial);
        app.WriteGuard.FailWrites = true;
        using HttpResponseMessage response = await app.GetAsync("serialNumber=%20" + Serial + "%20", role);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement item = json.RootElement.GetProperty("data").GetProperty("items")[0];
        Assert.Equal(productId, item.GetProperty("productId").GetGuid());
        Assert.Equal(orderId, item.GetProperty("orderId").GetGuid());
        Assert.Equal(customerId, item.GetProperty("customerId").GetGuid());
        Assert.Equal(Serial, item.GetProperty("serialNumber").GetString());
        Assert.True(item.GetProperty("canReturn").GetBoolean());
        Assert.True(item.GetProperty("canRepair").GetBoolean());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("blockingCode").ValueKind);
        Assert.Empty(item.GetProperty("holdingTickets").EnumerateArray());
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Customer", HttpStatusCode.Forbidden)]
    public async Task Serial_owner_information_is_not_public_or_customer_accessible(string? role, HttpStatusCode expected)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        using HttpResponseMessage response = await app.GetAsync("serialNumber=" + Serial, role);
        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData("serialNumber=")]
    [InlineData("serialNumber=%20%20")]
    [InlineData("serialNumber=abc%00def")]
    [InlineData("serialNumber=valid&productId=00000000-0000-0000-0000-000000000000")]
    [InlineData("serialNumber=valid&productId=invalid")]
    public async Task Invalid_lookup_fields_are_rejected_before_querying(string query)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        using HttpResponseMessage response = await app.GetAsync(query);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Overlong_serial_and_empty_actor_are_rejected()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        using HttpResponseMessage longSerial = await app.GetAsync("serialNumber=" + new string('X', 101));
        Assert.Equal(HttpStatusCode.BadRequest, longSerial.StatusCode);
        using HttpResponseMessage actor = await app.GetAsync("serialNumber=" + Serial, actor: Guid.Empty);
        Assert.Equal(HttpStatusCode.BadRequest, actor.StatusCode);
    }

    [Fact]
    public async Task Unknown_serial_returns_empty_list_and_sql_text_is_a_literal_exact_match()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        Guid productId = Guid.NewGuid();
        await app.AddSaleAsync(productId, Serial);
        await app.AddUnitAsync(productId, Serial);
        Assert.Equal(0, (await LookupAsync(app, "serialNumber=missing")).GetArrayLength());
        Assert.Equal(0, (await LookupAsync(app, "serialNumber=" + Uri.EscapeDataString("' OR 1=1 --"))).GetArrayLength());
        Assert.Equal(0, (await LookupAsync(app, "serialNumber=" + Serial.ToLowerInvariant())).GetArrayLength());
    }

    [Fact]
    public async Task Same_serial_on_multiple_products_returns_candidates_and_product_filter_disambiguates()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        await app.AddSaleAsync(first, Serial);
        await app.AddSaleAsync(second, Serial);
        await app.AddUnitAsync(first, Serial);
        await app.AddUnitAsync(second, Serial);
        Assert.Equal(2, (await LookupAsync(app)).GetArrayLength());
        JsonElement filtered = await LookupAsync(app, $"serialNumber={Serial}&productId={second}");
        Assert.Equal(1, filtered.GetArrayLength());
        Assert.Equal(second, filtered[0].GetProperty("productId").GetGuid());
        Assert.Equal(0, (await LookupAsync(app, $"serialNumber={Serial}&productId={Guid.NewGuid()}")).GetArrayLength());
    }

    [Theory]
    [InlineData("APPROVED")]
    [InlineData("SHIPPING")]
    [InlineData("CANCELLED")]
    [InlineData("DELIVERED")]
    public async Task Resale_uses_the_new_owner_and_never_falls_back_to_an_old_delivered_sale(string value)
    {
        OrderStatus latestStatus = Enum.Parse<OrderStatus>(value);
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        Guid productId = Guid.NewGuid();
        Guid oldCustomer = Guid.NewGuid();
        Guid newCustomer = Guid.NewGuid();
        DateTimeOffset oldDate = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        Guid oldOrder = await app.AddSaleAsync(productId, Serial, customerId: oldCustomer, orderedAt: oldDate, active: false);
        await app.AddReturnAsync(oldOrder, productId, Serial, ReturnItemDecision.ACCEPTED, processed: true);
        Guid newOrder = await app.AddSaleAsync(productId, Serial, latestStatus, newCustomer, oldDate.AddDays(1));
        await app.AddUnitAsync(productId, Serial);
        JsonElement item = (await LookupAsync(app))[0];
        Assert.Equal(newOrder, item.GetProperty("orderId").GetGuid());
        Assert.Equal(newCustomer, item.GetProperty("customerId").GetGuid());
        Assert.Equal(latestStatus == OrderStatus.DELIVERED, item.GetProperty("canReturn").GetBoolean());
        if (latestStatus != OrderStatus.DELIVERED)
        {
            Assert.Equal(AfterSaleSerialBlockCode.OrderNotDelivered, item.GetProperty("blockingCode").GetString());
        }
    }

    [Theory]
    [InlineData("PENDING")]
    [InlineData("ACCEPTED")]
    [InlineData("REJECTED")]
    public async Task Return_holds_the_unit_until_inventory_or_physical_handover_is_recorded(string value)
    {
        ReturnItemDecision decision = Enum.Parse<ReturnItemDecision>(value);
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        Guid productId = Guid.NewGuid();
        Guid orderId = await app.AddSaleAsync(productId, Serial);
        await app.AddUnitAsync(productId, Serial);
        Guid ticketId = await app.AddReturnAsync(orderId, productId, Serial, decision);
        JsonElement item = (await LookupAsync(app))[0];
        Assert.Equal(AfterSaleSerialBlockCode.HeldByTicket, item.GetProperty("blockingCode").GetString());
        Assert.False(item.GetProperty("canReturn").GetBoolean());
        Assert.False(item.GetProperty("canRepair").GetBoolean());
        Assert.Equal(ticketId, item.GetProperty("holdingTickets")[0].GetProperty("ticketId").GetGuid());
        Assert.Equal("RETURN", item.GetProperty("holdingTickets")[0].GetProperty("ticketType").GetString());
    }

    [Fact]
    public async Task Rejected_and_handed_back_is_not_mistaken_for_an_accepted_return()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        Guid productId = Guid.NewGuid();
        Guid orderId = await app.AddSaleAsync(productId, Serial);
        await app.AddUnitAsync(productId, Serial);
        Guid ticketId = await app.AddReturnAsync(orderId, productId, Serial, ReturnItemDecision.REJECTED);
        Assert.False((await LookupAsync(app))[0].GetProperty("canReturn").GetBoolean());
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            (await db.ReturnTicketItems.SingleAsync(item => item.ReturnTicketId == ticketId)).ReturnedToCustomerAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();
        });
        Assert.True((await LookupAsync(app))[0].GetProperty("canReturn").GetBoolean());
    }

    [Fact]
    public async Task Accepted_and_stock_processed_in_the_current_sale_is_already_returned()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        Guid productId = Guid.NewGuid();
        Guid orderId = await app.AddSaleAsync(productId, Serial);
        await app.AddUnitAsync(productId, Serial, ProductUnitStatus.IN_STOCK);
        await app.AddReturnAsync(orderId, productId, Serial, ReturnItemDecision.ACCEPTED, processed: true);
        JsonElement item = (await LookupAsync(app))[0];
        Assert.Equal(AfterSaleSerialBlockCode.AlreadyReturned, item.GetProperty("blockingCode").GetString());
        Assert.False(item.GetProperty("canRepair").GetBoolean());
    }

    [Theory]
    [InlineData("CHECKING")]
    [InlineData("IN_PROGRESS")]
    [InlineData("READY_FOR_PICKUP")]
    [InlineData("CANCELLED")]
    [InlineData("COMPLETED")]
    public async Task Repair_without_actual_handover_still_holds_the_unit(string value)
    {
        RepairTicketItemStatus status = Enum.Parse<RepairTicketItemStatus>(value);
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        Guid productId = Guid.NewGuid();
        Guid orderId = await app.AddSaleAsync(productId, Serial);
        await app.AddUnitAsync(productId, Serial);
        Guid ticketId = await app.AddRepairAsync(orderId, productId, Serial, status, delivered: false);
        JsonElement item = (await LookupAsync(app))[0];
        Assert.Equal(AfterSaleSerialBlockCode.HeldByTicket, item.GetProperty("blockingCode").GetString());
        Assert.Equal(ticketId, item.GetProperty("holdingTickets")[0].GetProperty("ticketId").GetGuid());
    }

    [Theory]
    [InlineData("CANCELLED")]
    [InlineData("COMPLETED")]
    public async Task Repair_which_was_handed_back_does_not_permanently_block_return(string value)
    {
        RepairTicketItemStatus status = Enum.Parse<RepairTicketItemStatus>(value);
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        Guid productId = Guid.NewGuid();
        Guid orderId = await app.AddSaleAsync(productId, Serial);
        await app.AddUnitAsync(productId, Serial);
        await app.AddRepairAsync(orderId, productId, Serial, status, delivered: true);
        Assert.True((await LookupAsync(app))[0].GetProperty("canReturn").GetBoolean());
    }

    [Theory]
    [InlineData("IN_STOCK")]
    [InlineData("RESERVED")]
    [InlineData("DAMAGED")]
    public async Task Delivered_order_alone_is_not_enough_if_inventory_unit_is_not_sold(string value)
    {
        ProductUnitStatus status = Enum.Parse<ProductUnitStatus>(value);
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        Guid productId = Guid.NewGuid();
        await app.AddSaleAsync(productId, Serial);
        await app.AddUnitAsync(productId, Serial, status);
        Assert.Equal(AfterSaleSerialBlockCode.UnitNotSold, (await LookupAsync(app))[0].GetProperty("blockingCode").GetString());
    }

    [Fact]
    public async Task Missing_sale_or_missing_inventory_reports_a_blocked_candidate()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        Guid notSold = Guid.NewGuid();
        Guid missingInventory = Guid.NewGuid();
        await app.AddUnitAsync(notSold, Serial, ProductUnitStatus.IN_STOCK);
        await app.AddSaleAsync(missingInventory, Serial);
        JsonElement items = await LookupAsync(app);
        Assert.Equal(2, items.GetArrayLength());
        Dictionary<Guid, string?> codes = items.EnumerateArray().ToDictionary(item => item.GetProperty("productId").GetGuid(),
            item => item.GetProperty("blockingCode").GetString());
        Assert.Equal(AfterSaleSerialBlockCode.NoSale, codes[notSold]);
        Assert.Equal(AfterSaleSerialBlockCode.UnitNotFound, codes[missingInventory]);
    }
}

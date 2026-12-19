using System.Net;
using System.Text.Json;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Infrastructure.Persistence;
using AfterSaleModule.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class GetRepairBillingHttpTests
{
    private const string Endpoint = "/api/after-sale/repairs/management";

    [Fact]
    public async Task Missing_ticket_returns_not_found()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();

        using HttpResponseMessage response = await GetBillingAsync(app, Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Empty_ticket_is_not_payable_and_returns_reason()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        BillingTicketSeed seed = await SeedTicketAsync(app);

        using HttpResponseMessage response = await GetBillingAsync(app, seed.TicketId);

        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement data = json.RootElement.GetProperty("data");
        Assert.Equal(JsonValueKind.Null, data.GetProperty("amountPayable").ValueKind);
        Assert.False(data.GetProperty("readyToPay").GetBoolean());
        Assert.Empty(data.GetProperty("items").EnumerateArray());
        Assert.Contains(data.GetProperty("reasons").EnumerateArray(),
            reason => reason.GetProperty("code").GetString() == "NoItems");
    }

    [Fact]
    public async Task Positive_approved_billing_returns_total_and_item_details()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        BillingTicketSeed seed = await SeedTicketAsync(app, new BillingItemSeed(250000));

        using HttpResponseMessage response = await GetBillingAsync(app, seed.TicketId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement data = json.RootElement.GetProperty("data");
        Assert.Equal(seed.TicketId, data.GetProperty("repairTicketId").GetGuid());
        Assert.Equal(seed.CustomerId, data.GetProperty("customerId").GetGuid());
        Assert.Equal(250000, data.GetProperty("amountPayable").GetInt64());
        Assert.True(data.GetProperty("readyToPay").GetBoolean());
        Assert.Equal(1, data.GetProperty("items").GetArrayLength());
        JsonElement item = data.GetProperty("items")[0];
        Assert.Equal(seed.ItemIds[0], item.GetProperty("repairTicketItemId").GetGuid());
        Assert.Equal("READY_FOR_PICKUP", item.GetProperty("status").GetString());
        Assert.Equal(250000, item.GetProperty("amount").GetInt64());
        Assert.True(item.GetProperty("isValid").GetBoolean());
        Assert.Empty(item.GetProperty("reasons").EnumerateArray());
        Assert.Empty(data.GetProperty("reasons").EnumerateArray());
    }

    [Fact]
    public async Task Valid_free_ticket_returns_zero_and_is_not_ready_to_pay()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        BillingTicketSeed seed = await SeedTicketAsync(app, new BillingItemSeed(0));

        using HttpResponseMessage response = await GetBillingAsync(app, seed.TicketId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement data = json.RootElement.GetProperty("data");
        Assert.Equal(0, data.GetProperty("amountPayable").GetInt64());
        Assert.False(data.GetProperty("readyToPay").GetBoolean());
    }

    [Fact]
    public async Task Unfinalized_item_makes_whole_ticket_not_payable_and_has_reason()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        BillingTicketSeed seed = await SeedTicketAsync(app,
            new BillingItemSeed(100), new BillingItemSeed(null));

        using HttpResponseMessage response = await GetBillingAsync(app, seed.TicketId);

        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement data = json.RootElement.GetProperty("data");
        JsonElement items = data.GetProperty("items");
        Assert.Equal(JsonValueKind.Null, data.GetProperty("amountPayable").ValueKind);
        Assert.False(data.GetProperty("readyToPay").GetBoolean());
        JsonElement invalidItem = items.EnumerateArray().Single(item =>
            item.GetProperty("repairTicketItemId").GetGuid() == seed.ItemIds[1]);
        Assert.False(invalidItem.GetProperty("isValid").GetBoolean());
        Assert.Contains(invalidItem.GetProperty("reasons").EnumerateArray(),
            reason => reason.GetProperty("code").GetString() == "AmountNotFinalized");
    }

    [Fact]
    public async Task Unapproved_item_makes_billing_not_payable()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        BillingTicketSeed seed = await SeedTicketAsync(app, new BillingItemSeed(100, approved: false));

        using HttpResponseMessage response = await GetBillingAsync(app, seed.TicketId);

        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement data = json.RootElement.GetProperty("data");
        Assert.False(data.GetProperty("readyToPay").GetBoolean());
        Assert.Contains(data.GetProperty("reasons").EnumerateArray(),
            reason => reason.GetProperty("code").GetString() == "CustomerApprovalMissing");
    }

    [Fact]
    public async Task Valid_cancelled_item_is_zero_fee_without_approval_or_delivery()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        BillingTicketSeed seed = await SeedTicketAsync(app,
            new BillingItemSeed(0, RepairTicketItemStatus.CANCELLED, approved: false,
                deliveredToCustomer: false));
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            RepairTicketItemDbModel item = await db.RepairTicketItems.SingleAsync();
            item.RepairType = null;
            item.CheckingResult = null;
            item.SolutionDescription = null;
            item.RepairFinishedAt = null;
            await db.SaveChangesAsync();
        });

        using HttpResponseMessage response = await GetBillingAsync(app, seed.TicketId);

        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement data = json.RootElement.GetProperty("data");
        Assert.Equal(0, data.GetProperty("amountPayable").GetInt64());
        Assert.False(data.GetProperty("readyToPay").GetBoolean());
        Assert.True(data.GetProperty("items")[0].GetProperty("isValid").GetBoolean());
    }

    [Fact]
    public async Task Invalid_quote_data_returns_reason_instead_of_payable_amount()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        BillingTicketSeed seed = await SeedTicketAsync(app, new BillingItemSeed(100));
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            RepairTicketItemDbModel item = await db.RepairTicketItems.SingleAsync();
            item.SolutionDescription = "   ";
            await db.SaveChangesAsync();
        });

        using HttpResponseMessage response = await GetBillingAsync(app, seed.TicketId);

        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement data = json.RootElement.GetProperty("data");
        Assert.False(data.GetProperty("readyToPay").GetBoolean());
        Assert.Contains(data.GetProperty("items")[0].GetProperty("reasons").EnumerateArray(),
            reason => reason.GetProperty("code").GetString() == "SolutionDescriptionMissing");
    }

    [Fact]
    public async Task Overflow_returns_not_ready_with_reason()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        BillingTicketSeed seed = await SeedTicketAsync(app,
            new BillingItemSeed(long.MaxValue), new BillingItemSeed(1));

        using HttpResponseMessage response = await GetBillingAsync(app, seed.TicketId);

        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement data = json.RootElement.GetProperty("data");
        Assert.False(data.GetProperty("readyToPay").GetBoolean());
        Assert.Contains(data.GetProperty("reasons").EnumerateArray(),
            reason => reason.GetProperty("code").GetString() == "TotalOverflow");
    }

    [Theory]
    [InlineData("Staff", HttpStatusCode.OK)]
    [InlineData("Business Admin", HttpStatusCode.OK)]
    [InlineData("Technical Admin", HttpStatusCode.OK)]
    [InlineData("Customer", HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Endpoint_requires_staff_or_administrator(string? role, HttpStatusCode expectedStatus)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        BillingTicketSeed seed = await SeedTicketAsync(app, new BillingItemSeed(100));

        using HttpResponseMessage response = await GetBillingAsync(app, seed.TicketId, role);

        Assert.Equal(expectedStatus, response.StatusCode);
    }

    [Fact]
    public async Task Empty_ticket_id_is_rejected_by_validation()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();

        using HttpResponseMessage response = await GetBillingAsync(app, Guid.Empty);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static async Task<BillingTicketSeed> SeedTicketAsync(AfterSaleLookupTestApp app,
        params BillingItemSeed[] itemSeeds)
    {
        Guid customerId = Guid.NewGuid();
        RepairTicketDbModel ticket = AfterSaleDbModelTests.NewRepairTicket(customerId);
        foreach (BillingItemSeed itemSeed in itemSeeds)
        {
            string serial = $"BILL-{Guid.NewGuid():N}";
            RepairTicketItemDbModel item = AfterSaleDbModelTests.NewRepairItem(
                ticket.Id, serial, itemSeed.Amount);
            item.Status = itemSeed.Status;
            item.RepairFinishedAt = itemSeed.Status == RepairTicketItemStatus.READY_FOR_PICKUP
                || itemSeed.Status == RepairTicketItemStatus.COMPLETED ? DateTimeOffset.UtcNow : null;
            item.CustomerApprovedAt = itemSeed.approved ? DateTimeOffset.UtcNow : null;
            item.CustomerApprovalRecordedBy = itemSeed.approved ? Guid.NewGuid() : null;
            item.DeliveredToCustomerAt = itemSeed.deliveredToCustomer
                ? DateTimeOffset.UtcNow
                : null;
            ticket.Items.Add(item);
        }

        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            db.RepairTickets.Add(ticket);
            await db.SaveChangesAsync();
        });

        return new BillingTicketSeed(ticket.Id, customerId,
            ticket.Items.Select(item => item.Id).ToList());
    }

    private static Task<HttpResponseMessage> GetBillingAsync(AfterSaleLookupTestApp app,
        Guid ticketId, string? role = "Staff")
    {
        string path = $"{Endpoint}/{ticketId:D}/billing";
        return app.SendAsync(HttpMethod.Get, path, role: role);
    }

    private sealed record BillingItemSeed(long? Amount,
        RepairTicketItemStatus Status = RepairTicketItemStatus.READY_FOR_PICKUP,
        bool approved = true,
        bool deliveredToCustomer = false);

    private sealed record BillingTicketSeed(Guid TicketId, Guid CustomerId, List<Guid> ItemIds);
}

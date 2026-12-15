using System.Net;
using System.Text.Json;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class StartRepairItemHttpTests
{
    private const string Endpoint = "/api/after-sale/repairs/management";

    [Fact]
    public async Task Starts_approved_quote_and_preserves_quote_and_approval_data()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId) = await CreateRepairAsync(app, RepairType.REPAIR, 125000,
            approved: true);
        DateTimeOffset previousUpdatedAt = await GetItemUpdatedAtAsync(app, itemId);
        Guid actorId = Guid.NewGuid();

        using HttpResponseMessage response = await SendStartAsync(app, ticketId, itemId, actorId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement data = json.RootElement.GetProperty("data");
        Assert.Equal(ticketId, data.GetProperty("repairTicketId").GetGuid());
        Assert.Equal(itemId, data.GetProperty("repairTicketItemId").GetGuid());
        Assert.Equal("IN_PROGRESS", data.GetProperty("itemStatus").GetString());
        Assert.Equal("IN_PROGRESS", data.GetProperty("ticketStatus").GetString());
        DateTimeOffset updatedAt = data.GetProperty("updatedAt").GetDateTimeOffset();
        Assert.Equal(TimeSpan.Zero, updatedAt.Offset);
        Assert.True(updatedAt > previousUpdatedAt);

        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            var item = await db.RepairTicketItems.SingleAsync();
            Assert.Equal(RepairTicketItemStatus.IN_PROGRESS, item.Status);
            Assert.Equal(RepairType.REPAIR, item.RepairType);
            Assert.Equal("Đã kiểm tra", item.CheckingResult);
            Assert.Equal("Thay cụm nguồn", item.SolutionDescription);
            Assert.Equal(125000, item.TotalAmount);
            Assert.NotNull(item.CustomerApprovedAt);
            Assert.NotNull(item.CustomerApprovalRecordedBy);
            Assert.Equal(updatedAt, item.UpdatedAt);
            Assert.Null(item.RepairFinishedAt);
            Assert.Null(item.DeliveredToCustomerAt);
        });
    }

    [Fact]
    public async Task Free_quote_without_approval_is_rejected()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId) = await CreateRepairAsync(app, RepairType.WARRANTY, 0,
            approved: false);

        using HttpResponseMessage response = await SendStartAsync(app, ticketId, itemId, Guid.NewGuid());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(RepairTicketItemStatus.CHECKING, await GetItemStatusAsync(app, itemId));
    }

    [Fact]
    public async Task Missing_or_foreign_item_returns_not_found()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, _) = await CreateRepairAsync(app, RepairType.REPAIR, 50000, approved: true);
        (Guid otherTicketId, Guid foreignItemId) = await CreateRepairAsync(app, RepairType.REPAIR, 70000, approved: true);

        using HttpResponseMessage missing = await SendStartAsync(app, ticketId, Guid.NewGuid(), Guid.NewGuid());
        using HttpResponseMessage foreign = await SendStartAsync(app, ticketId, foreignItemId, Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.NotEqual(ticketId, otherTicketId);
    }

    [Fact]
    public async Task Missing_ticket_returns_not_found()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();

        using HttpResponseMessage response = await SendStartAsync(app, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Empty_ids_are_rejected_by_validation()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();

        using HttpResponseMessage actor = await SendStartAsync(app, Guid.NewGuid(), Guid.NewGuid(), Guid.Empty);
        using HttpResponseMessage ticket = await SendStartAsync(app, Guid.Empty, Guid.NewGuid(), Guid.NewGuid());
        using HttpResponseMessage item = await SendStartAsync(app, Guid.NewGuid(), Guid.Empty, Guid.NewGuid());

        Assert.Equal(HttpStatusCode.BadRequest, actor.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, ticket.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, item.StatusCode);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Customer", HttpStatusCode.Forbidden)]
    public async Task Start_requires_staff_or_administrator(string? role, HttpStatusCode expected)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId) = await CreateRepairAsync(app, RepairType.REPAIR, 10000,
            approved: true);

        using HttpResponseMessage response = await SendStartAsync(app, ticketId, itemId, Guid.NewGuid(), role);

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Repeated_start_is_idempotent_and_keeps_item_timestamp()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId) = await CreateRepairAsync(app, RepairType.WARRANTY, 0,
            approved: true);
        using HttpResponseMessage first = await SendStartAsync(app, ticketId, itemId, Guid.NewGuid());
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        DateTimeOffset firstUpdatedAt = await GetItemUpdatedAtAsync(app, itemId);

        using HttpResponseMessage second = await SendStartAsync(app, ticketId, itemId, Guid.NewGuid());

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await second.Content.ReadAsStringAsync());
        Assert.Equal("IN_PROGRESS", json.RootElement.GetProperty("data").GetProperty("itemStatus").GetString());
        Assert.Equal(firstUpdatedAt, json.RootElement.GetProperty("data").GetProperty("updatedAt").GetDateTimeOffset());
        Assert.Equal(firstUpdatedAt, await GetItemUpdatedAtAsync(app, itemId));
    }

    [Fact]
    public async Task Non_checking_state_is_rejected()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId) = await CreateRepairAsync(app, RepairType.REPAIR, 50000,
            approved: true, status: RepairTicketItemStatus.READY_FOR_PICKUP);

        using HttpResponseMessage response = await SendStartAsync(app, ticketId, itemId, Guid.NewGuid());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(RepairTicketItemStatus.READY_FOR_PICKUP, await GetItemStatusAsync(app, itemId));
    }

    private static async Task<(Guid TicketId, Guid ItemId)> CreateRepairAsync(AfterSaleLookupTestApp app,
        RepairType? repairType, long? amount, bool approved,
        RepairTicketItemStatus status = RepairTicketItemStatus.CHECKING)
    {
        Guid ticketId = await app.AddRepairAsync(Guid.NewGuid(), Guid.NewGuid(),
            $"START-{Guid.NewGuid():N}", status, delivered: false);
        Guid itemId = await app.WithServiceAsync<AfterSaleDbContext, Guid>(async db =>
            await db.RepairTicketItems.Where(item => item.RepairTicketId == ticketId)
                .Select(item => item.Id).SingleAsync());
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            var item = await db.RepairTicketItems.SingleAsync(stored => stored.Id == itemId);
            item.RepairType = repairType;
            item.CheckingResult = "Đã kiểm tra";
            item.SolutionDescription = repairType == RepairType.WARRANTY
                ? "Sửa miễn phí"
                : "Thay cụm nguồn";
            item.TotalAmount = amount;
            if (approved)
            {
                item.CustomerApprovedAt = DateTimeOffset.UtcNow;
                item.CustomerApprovalRecordedBy = Guid.NewGuid();
            }
            await db.SaveChangesAsync();
        });
        return (ticketId, itemId);
    }

    private static Task<HttpResponseMessage> SendStartAsync(AfterSaleLookupTestApp app,
        Guid ticketId, Guid itemId, Guid actorId, string? role = "Staff")
    {
        string path = $"{Endpoint}/{ticketId:D}/items/{itemId:D}/start";
        return app.SendAsync(HttpMethod.Put, path, role: role, actor: actorId);
    }

    private static Task<RepairTicketItemStatus> GetItemStatusAsync(AfterSaleLookupTestApp app, Guid itemId)
    {
        return app.WithServiceAsync<AfterSaleDbContext, RepairTicketItemStatus>(async db =>
            await db.RepairTicketItems.Where(item => item.Id == itemId)
                .Select(item => item.Status).SingleAsync());
    }

    private static Task<DateTimeOffset> GetItemUpdatedAtAsync(AfterSaleLookupTestApp app, Guid itemId)
    {
        return app.WithServiceAsync<AfterSaleDbContext, DateTimeOffset>(async db =>
            await db.RepairTicketItems.Where(item => item.Id == itemId)
                .Select(item => item.UpdatedAt).SingleAsync());
    }
}

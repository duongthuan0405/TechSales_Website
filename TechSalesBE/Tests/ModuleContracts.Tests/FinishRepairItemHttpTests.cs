using System.Net;
using System.Text.Json;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Infrastructure.Persistence;
using AfterSaleModule.Presentation.DTOs;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class FinishRepairItemHttpTests
{
    private const string Endpoint = "/api/after-sale/repairs/management";

    [Fact]
    public async Task Finishes_repair_and_keeps_approved_amount_and_handoff_fields()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId) = await CreateStartedRepairAsync(app);
        DateTimeOffset approvedAt = await app.WithServiceAsync<AfterSaleDbContext, DateTimeOffset>(
            async db => await db.RepairTicketItems.Where(item => item.Id == itemId)
                .Select(item => item.CustomerApprovedAt!.Value).SingleAsync());
        Guid approverId = await app.WithServiceAsync<AfterSaleDbContext, Guid>(async db =>
            await db.RepairTicketItems.Where(item => item.Id == itemId)
                .Select(item => item.CustomerApprovalRecordedBy!.Value).SingleAsync());

        using HttpResponseMessage response = await SendFinishAsync(app, ticketId, itemId,
            "  Đã thay cụm nguồn và kiểm tra tải  ");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement data = json.RootElement.GetProperty("data");
        Assert.Equal(ticketId, data.GetProperty("repairTicketId").GetGuid());
        Assert.Equal(itemId, data.GetProperty("repairTicketItemId").GetGuid());
        Assert.Equal("Đã thay cụm nguồn và kiểm tra tải", data.GetProperty("solutionDescription").GetString());
        Assert.Equal("READY_FOR_PICKUP", data.GetProperty("itemStatus").GetString());
        Assert.Equal("READY_FOR_PICKUP", data.GetProperty("ticketStatus").GetString());
        DateTimeOffset finishedAt = data.GetProperty("repairFinishedAt").GetDateTimeOffset();
        Assert.Equal(TimeSpan.Zero, finishedAt.Offset);
        Assert.Equal(finishedAt, data.GetProperty("updatedAt").GetDateTimeOffset());

        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            var item = await db.RepairTicketItems.SingleAsync();
            Assert.Equal(RepairTicketItemStatus.READY_FOR_PICKUP, item.Status);
            Assert.Equal("Đã thay cụm nguồn và kiểm tra tải", item.SolutionDescription);
            Assert.Equal(125000, item.TotalAmount);
            Assert.Equal(approvedAt, item.CustomerApprovedAt);
            Assert.Equal(approverId, item.CustomerApprovalRecordedBy);
            Assert.Equal(finishedAt, item.RepairFinishedAt);
            Assert.Null(item.DeliveredToCustomerAt);
        });
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Empty_work_description_is_rejected(string? solutionDescription)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId) = await CreateStartedRepairAsync(app);

        using HttpResponseMessage response = await SendFinishAsync(app, ticketId, itemId, solutionDescription);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(RepairTicketItemStatus.IN_PROGRESS, await GetItemStatusAsync(app, itemId));
    }

    [Fact]
    public async Task Missing_ticket_or_item_returns_not_found()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, _) = await CreateStartedRepairAsync(app);

        using HttpResponseMessage missingTicket = await SendFinishAsync(app, Guid.NewGuid(), Guid.NewGuid(), "Đã sửa");
        using HttpResponseMessage missingItem = await SendFinishAsync(app, ticketId, Guid.NewGuid(), "Đã sửa");

        Assert.Equal(HttpStatusCode.NotFound, missingTicket.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingItem.StatusCode);
    }

    [Fact]
    public async Task Invalid_ids_are_rejected_by_validation()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();

        using HttpResponseMessage actor = await SendFinishAsync(app, Guid.NewGuid(), Guid.NewGuid(), "Đã sửa", Guid.Empty);
        using HttpResponseMessage ticket = await SendFinishAsync(app, Guid.Empty, Guid.NewGuid(), "Đã sửa");
        using HttpResponseMessage item = await SendFinishAsync(app, Guid.NewGuid(), Guid.Empty, "Đã sửa");

        Assert.Equal(HttpStatusCode.BadRequest, actor.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, ticket.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, item.StatusCode);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Customer", HttpStatusCode.Forbidden)]
    public async Task Finish_requires_staff_or_administrator(string? role, HttpStatusCode expected)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId) = await CreateStartedRepairAsync(app);

        using HttpResponseMessage response = await SendFinishAsync(app, ticketId, itemId,
            "Đã sửa", role: role);

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Repeating_same_normalized_description_is_idempotent()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId) = await CreateStartedRepairAsync(app);
        using HttpResponseMessage first = await SendFinishAsync(app, ticketId, itemId, "Đã thay linh kiện");
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        using JsonDocument firstJson = JsonDocument.Parse(await first.Content.ReadAsStringAsync());
        DateTimeOffset originalFinishedAt = firstJson.RootElement.GetProperty("data")
            .GetProperty("repairFinishedAt").GetDateTimeOffset();

        using HttpResponseMessage second = await SendFinishAsync(app, ticketId, itemId,
            "  Đã thay linh kiện  ");

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        using JsonDocument secondJson = JsonDocument.Parse(await second.Content.ReadAsStringAsync());
        JsonElement data = secondJson.RootElement.GetProperty("data");
        Assert.Equal(originalFinishedAt, data.GetProperty("repairFinishedAt").GetDateTimeOffset());
        Assert.Equal("READY_FOR_PICKUP", data.GetProperty("itemStatus").GetString());
        Assert.Equal(originalFinishedAt, await GetRepairFinishedAtAsync(app, itemId));
    }

    [Fact]
    public async Task Different_description_after_finish_returns_conflict_without_overwriting()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId) = await CreateStartedRepairAsync(app);
        using HttpResponseMessage first = await SendFinishAsync(app, ticketId, itemId, "Đã thay linh kiện");
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        DateTimeOffset originalFinishedAt = await GetRepairFinishedAtAsync(app, itemId);

        using HttpResponseMessage second = await SendFinishAsync(app, ticketId, itemId, "Nội dung khác");

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            var item = await db.RepairTicketItems.SingleAsync();
            Assert.Equal("Đã thay linh kiện", item.SolutionDescription);
            Assert.Equal(originalFinishedAt, item.RepairFinishedAt);
            Assert.Equal(RepairTicketItemStatus.READY_FOR_PICKUP, item.Status);
            Assert.Null(item.DeliveredToCustomerAt);
        });
    }

    [Fact]
    public async Task Non_in_progress_state_is_rejected()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId) = await CreateStartedRepairAsync(app);
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            var item = await db.RepairTicketItems.SingleAsync();
            item.Status = RepairTicketItemStatus.CHECKING;
            await db.SaveChangesAsync();
        });

        using HttpResponseMessage response = await SendFinishAsync(app, ticketId, itemId, "Đã sửa");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(RepairTicketItemStatus.CHECKING, await GetItemStatusAsync(app, itemId));
    }

    private static async Task<(Guid TicketId, Guid ItemId)> CreateStartedRepairAsync(AfterSaleLookupTestApp app)
    {
        Guid ticketId = await app.AddRepairAsync(Guid.NewGuid(), Guid.NewGuid(),
            $"FINISH-{Guid.NewGuid():N}", RepairTicketItemStatus.IN_PROGRESS, delivered: false);
        Guid itemId = await app.WithServiceAsync<AfterSaleDbContext, Guid>(async db =>
            await db.RepairTicketItems.Where(item => item.RepairTicketId == ticketId)
                .Select(item => item.Id).SingleAsync());
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            var item = await db.RepairTicketItems.SingleAsync(stored => stored.Id == itemId);
            item.RepairType = RepairType.REPAIR;
            item.CheckingResult = "Hỏng nguồn";
            item.SolutionDescription = "Phương án báo giá";
            item.TotalAmount = 125000;
            item.CustomerApprovedAt = DateTimeOffset.UtcNow;
            item.CustomerApprovalRecordedBy = Guid.NewGuid();
            await db.SaveChangesAsync();
        });
        return (ticketId, itemId);
    }

    private static Task<HttpResponseMessage> SendFinishAsync(AfterSaleLookupTestApp app,
        Guid ticketId, Guid itemId, string? solutionDescription, Guid? actorId = null, string? role = "Staff")
    {
        string path = $"{Endpoint}/{ticketId:D}/items/{itemId:D}/finish";
        FinishRepairItemRequest request = new FinishRepairItemRequest(solutionDescription);
        return app.SendAsync(HttpMethod.Put, path, request, role, actorId);
    }

    private static Task<RepairTicketItemStatus> GetItemStatusAsync(AfterSaleLookupTestApp app, Guid itemId)
    {
        return app.WithServiceAsync<AfterSaleDbContext, RepairTicketItemStatus>(async db =>
            await db.RepairTicketItems.Where(item => item.Id == itemId)
                .Select(item => item.Status).SingleAsync());
    }

    private static Task<DateTimeOffset> GetRepairFinishedAtAsync(AfterSaleLookupTestApp app, Guid itemId)
    {
        return app.WithServiceAsync<AfterSaleDbContext, DateTimeOffset>(async db =>
            await db.RepairTicketItems.Where(item => item.Id == itemId)
                .Select(item => item.RepairFinishedAt!.Value).SingleAsync());
    }
}

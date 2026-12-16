using System.Net;
using System.Text.Json;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class ApproveRepairQuoteHttpTests
{
    private const string Endpoint = "/api/after-sale/repairs/management";

    [Fact]
    public async Task Approves_free_warranty_quote_and_records_actor_from_jwt()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId) = await CreatePreparedRepairAsync(app, RepairType.WARRANTY, 0);
        Guid actorId = Guid.NewGuid();

        using HttpResponseMessage response = await SendApproveAsync(app, ticketId, itemId, actorId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement data = json.RootElement.GetProperty("data");
        Assert.Equal(ticketId, data.GetProperty("repairTicketId").GetGuid());
        Assert.Equal(itemId, data.GetProperty("repairTicketItemId").GetGuid());
        Assert.Equal("WARRANTY", data.GetProperty("repairType").GetString());
        Assert.Equal("Kiểm tra xong", data.GetProperty("checkingResult").GetString());
        Assert.Equal("Sửa miễn phí", data.GetProperty("solutionDescription").GetString());
        Assert.Equal(0, data.GetProperty("totalAmount").GetInt64());
        Assert.Equal(actorId, data.GetProperty("customerApprovalRecordedBy").GetGuid());
        Assert.Equal("CHECKING", data.GetProperty("itemStatus").GetString());
        Assert.Equal("CHECKING", data.GetProperty("ticketStatus").GetString());
        DateTimeOffset approvedAt = data.GetProperty("customerApprovedAt").GetDateTimeOffset();
        Assert.Equal(TimeSpan.Zero, approvedAt.Offset);

        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            var item = await db.RepairTicketItems.SingleAsync();
            Assert.Equal(approvedAt, item.CustomerApprovedAt);
            Assert.Equal(actorId, item.CustomerApprovalRecordedBy);
            Assert.Equal(RepairType.WARRANTY, item.RepairType);
            Assert.Equal("Kiểm tra xong", item.CheckingResult);
            Assert.Equal("Sửa miễn phí", item.SolutionDescription);
            Assert.Equal(0, item.TotalAmount);
            Assert.Equal(RepairTicketItemStatus.CHECKING, item.Status);
            Assert.Null(item.RepairFinishedAt);
            Assert.Null(item.DeliveredToCustomerAt);
        });
    }

    [Fact]
    public async Task Approves_repair_quote_with_positive_amount()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId) = await CreatePreparedRepairAsync(app, RepairType.REPAIR, 125000);

        using HttpResponseMessage response = await SendApproveAsync(app, ticketId, itemId, Guid.NewGuid());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement data = json.RootElement.GetProperty("data");
        Assert.Equal("REPAIR", data.GetProperty("repairType").GetString());
        Assert.Equal(125000, data.GetProperty("totalAmount").GetInt64());
    }

    [Fact]
    public async Task Repeated_approval_preserves_original_timestamp_actor_quote_and_status()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId) = await CreatePreparedRepairAsync(app, RepairType.REPAIR, 75000);
        Guid firstActor = Guid.NewGuid();
        using HttpResponseMessage first = await SendApproveAsync(app, ticketId, itemId, firstActor);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        string firstBody = await first.Content.ReadAsStringAsync();

        using HttpResponseMessage second = await SendApproveAsync(app, ticketId, itemId, Guid.NewGuid());

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        using JsonDocument firstJson = JsonDocument.Parse(firstBody);
        using JsonDocument secondJson = JsonDocument.Parse(await second.Content.ReadAsStringAsync());
        JsonElement firstData = firstJson.RootElement.GetProperty("data");
        JsonElement secondData = secondJson.RootElement.GetProperty("data");
        Assert.Equal(firstData.GetProperty("customerApprovedAt").GetDateTimeOffset(),
            secondData.GetProperty("customerApprovedAt").GetDateTimeOffset());
        Assert.Equal(firstActor, secondData.GetProperty("customerApprovalRecordedBy").GetGuid());
        Assert.Equal(firstData.GetProperty("repairType").GetString(), secondData.GetProperty("repairType").GetString());
        Assert.Equal(firstData.GetProperty("checkingResult").GetString(), secondData.GetProperty("checkingResult").GetString());
        Assert.Equal(firstData.GetProperty("solutionDescription").GetString(), secondData.GetProperty("solutionDescription").GetString());
        Assert.Equal(firstData.GetProperty("totalAmount").GetInt64(), secondData.GetProperty("totalAmount").GetInt64());

        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            var item = await db.RepairTicketItems.SingleAsync();
            Assert.Equal(firstActor, item.CustomerApprovalRecordedBy);
            Assert.Equal(firstData.GetProperty("customerApprovedAt").GetDateTimeOffset(), item.CustomerApprovedAt);
        });
    }

    [Fact]
    public async Task Missing_ticket_returns_not_found()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();

        using HttpResponseMessage response = await SendApproveAsync(app, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Missing_or_foreign_item_returns_not_found()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, _) = await CreatePreparedRepairAsync(app, RepairType.REPAIR, 50000);
        (Guid otherTicketId, Guid otherItemId) = await CreatePreparedRepairAsync(app, RepairType.WARRANTY, 0);

        using HttpResponseMessage missing = await SendApproveAsync(app, ticketId, Guid.NewGuid(), Guid.NewGuid());
        using HttpResponseMessage foreign = await SendApproveAsync(app, ticketId, otherItemId, Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.NotEqual(ticketId, otherTicketId);
    }

    [Theory]
    [InlineData((int)RepairTicketItemStatus.IN_PROGRESS)]
    [InlineData((int)RepairTicketItemStatus.READY_FOR_PICKUP)]
    [InlineData((int)RepairTicketItemStatus.COMPLETED)]
    [InlineData((int)RepairTicketItemStatus.CANCELLED)]
    public async Task Unapproved_item_must_be_checking(int statusValue)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        RepairTicketItemStatus status = (RepairTicketItemStatus)statusValue;
        (Guid ticketId, Guid itemId) = await CreatePreparedRepairAsync(app, RepairType.REPAIR, 1000, status);

        using HttpResponseMessage response = await SendApproveAsync(app, ticketId, itemId, Guid.NewGuid());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Theory]
    [InlineData(false, false, "valid", "result", "solution", 0L)]
    [InlineData(true, true, "undefined", "result", "solution", 0L)]
    [InlineData(true, true, "REPAIR", null, "solution", 0L)]
    [InlineData(true, true, "REPAIR", "   ", "solution", 0L)]
    [InlineData(true, true, "REPAIR", "result", null, 0L)]
    [InlineData(true, true, "REPAIR", "result", "   ", 0L)]
    [InlineData(true, true, "REPAIR", "result", "solution", null)]
    public async Task Incomplete_or_invalid_quote_cannot_be_approved(bool hasType, bool hasTexts,
        string? repairType, string? checkingResult, string? solution, long? amount)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId) = await CreatePreparedRepairAsync(app, RepairType.REPAIR, 5000);
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            var item = await db.RepairTicketItems.SingleAsync();
            if (!hasType)
            {
                item.RepairType = null;
            }
            else if (repairType == "undefined")
            {
                item.RepairType = (RepairType)999;
            }
            else
            {
                item.RepairType = Enum.Parse<RepairType>(repairType!);
            }
            item.CheckingResult = hasTexts ? checkingResult : null;
            item.SolutionDescription = hasTexts ? solution : null;
            item.TotalAmount = amount;
            await db.SaveChangesAsync();
        });

        using HttpResponseMessage response = await SendApproveAsync(app, ticketId, itemId, Guid.NewGuid());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            var item = await db.RepairTicketItems.SingleAsync();
            Assert.Null(item.CustomerApprovedAt);
            Assert.Null(item.CustomerApprovalRecordedBy);
        });
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Customer", HttpStatusCode.Forbidden)]
    public async Task Approval_requires_staff_or_administrator(string? role, HttpStatusCode expected)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId) = await CreatePreparedRepairAsync(app, RepairType.WARRANTY, 0);

        using HttpResponseMessage response = await SendApproveAsync(app, ticketId, itemId, Guid.NewGuid(), role);

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Persistence_failure_rolls_back_approval_fields()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId) = await CreatePreparedRepairAsync(app, RepairType.REPAIR, 50000);
        DateTimeOffset originalTicketUpdatedAt = await app.WithServiceAsync<AfterSaleDbContext, DateTimeOffset>(
            async db => await db.RepairTickets.Where(ticket => ticket.Id == ticketId)
                .Select(ticket => ticket.UpdatedAt).SingleAsync());
        DateTimeOffset originalItemUpdatedAt = await app.WithServiceAsync<AfterSaleDbContext, DateTimeOffset>(
            async db => await db.RepairTicketItems.Where(item => item.Id == itemId)
                .Select(item => item.UpdatedAt).SingleAsync());
        app.SaveFailure.FailAfterSave = true;

        using HttpResponseMessage response = await SendApproveAsync(app, ticketId, itemId, Guid.NewGuid());

        app.SaveFailure.FailAfterSave = false;
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            var ticket = await db.RepairTickets.SingleAsync();
            var item = await db.RepairTicketItems.SingleAsync();
            Assert.Equal(originalTicketUpdatedAt, ticket.UpdatedAt);
            Assert.Equal(originalItemUpdatedAt, item.UpdatedAt);
            Assert.Null(item.CustomerApprovedAt);
            Assert.Null(item.CustomerApprovalRecordedBy);
            Assert.Equal(RepairType.REPAIR, item.RepairType);
            Assert.Equal(50000, item.TotalAmount);
            Assert.Equal(RepairTicketItemStatus.CHECKING, item.Status);
        });
    }

    [Fact]
    public async Task Sequential_approval_requests_do_not_overwrite_the_first_actor()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId) = await CreatePreparedRepairAsync(app, RepairType.REPAIR, 8000);
        Guid firstActor = Guid.NewGuid();
        using HttpResponseMessage first = await SendApproveAsync(app, ticketId, itemId, firstActor);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        using HttpResponseMessage second = await SendApproveAsync(app, ticketId, itemId, Guid.NewGuid());

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await second.Content.ReadAsStringAsync());
        Assert.Equal(firstActor, json.RootElement.GetProperty("data")
            .GetProperty("customerApprovalRecordedBy").GetGuid());
    }

    private static async Task<(Guid TicketId, Guid ItemId)> CreatePreparedRepairAsync(
        AfterSaleLookupTestApp app, RepairType repairType, long amount,
        RepairTicketItemStatus status = RepairTicketItemStatus.CHECKING)
    {
        Guid ticketId = await app.AddRepairAsync(Guid.NewGuid(), Guid.NewGuid(),
            $"APPROVE-{Guid.NewGuid():N}", status, delivered: false);
        Guid itemId = await app.WithServiceAsync<AfterSaleDbContext, Guid>(async db =>
            await db.RepairTicketItems.Where(item => item.RepairTicketId == ticketId)
                .Select(item => item.Id).SingleAsync());
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            var item = await db.RepairTicketItems.SingleAsync(stored => stored.Id == itemId);
            item.RepairType = repairType;
            item.CheckingResult = "Kiểm tra xong";
            item.SolutionDescription = repairType == RepairType.WARRANTY
                ? "Sửa miễn phí"
                : "Thay linh kiện";
            item.TotalAmount = amount;
            await db.SaveChangesAsync();
        });
        return (ticketId, itemId);
    }

    private static Task<HttpResponseMessage> SendApproveAsync(AfterSaleLookupTestApp app,
        Guid ticketId, Guid itemId, Guid actorId, string? role = "Staff")
    {
        string path = $"{Endpoint}/{ticketId:D}/items/{itemId:D}/approve-quote";
        return app.SendAsync(HttpMethod.Put, path, role: role, actor: actorId);
    }
}

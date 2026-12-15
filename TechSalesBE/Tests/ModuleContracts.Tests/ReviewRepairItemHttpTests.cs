using System.Net;
using System.Text.Json;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Infrastructure.Persistence;
using AfterSaleModule.Presentation.DTOs;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class ReviewRepairItemHttpTests
{
    private const string Endpoint = "/api/after-sale/repairs/management";

    [Fact]
    public async Task Reviews_warranty_quote_without_changing_item_progress()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId) = await CreateRepairAsync(app);

        using HttpResponseMessage response = await SendReviewAsync(app, ticketId, itemId,
            new ReviewRepairItemRequest("WARRANTY", "  Bo mạch lỗi  ", "  Sửa bảo hành miễn phí  ", 0));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement data = json.RootElement.GetProperty("data");
        Assert.Equal("WARRANTY", data.GetProperty("repairType").GetString());
        Assert.Equal("Bo mạch lỗi", data.GetProperty("checkingResult").GetString());
        Assert.Equal("Sửa bảo hành miễn phí", data.GetProperty("solutionDescription").GetString());
        Assert.Equal(0, data.GetProperty("totalAmount").GetInt64());
        Assert.Equal("CHECKING", data.GetProperty("itemStatus").GetString());
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            var item = await db.RepairTicketItems.SingleAsync();
            Assert.Equal(RepairTicketItemStatus.CHECKING, item.Status);
            Assert.Null(item.CustomerApprovedAt);
            Assert.Null(item.CustomerApprovalRecordedBy);
            Assert.Null(item.DeliveredToCustomerAt);
        });
    }

    [Fact]
    public async Task Reviews_repair_quote_with_positive_fee()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId) = await CreateRepairAsync(app);

        using HttpResponseMessage response = await SendReviewAsync(app, ticketId, itemId,
            new ReviewRepairItemRequest("REPAIR", "Không khởi động", "Thay cụm nguồn", 125000));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            var item = await db.RepairTicketItems.SingleAsync();
            Assert.Equal(RepairType.REPAIR, item.RepairType);
            Assert.Equal(125000, item.TotalAmount);
            Assert.Equal(RepairTicketItemStatus.CHECKING, item.Status);
        });
    }

    [Fact]
    public async Task Allows_reviewing_quote_again_while_item_is_unapproved_and_checking()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId) = await CreateRepairAsync(app);
        using HttpResponseMessage first = await SendReviewAsync(app, ticketId, itemId,
            new ReviewRepairItemRequest("REPAIR", "Lỗi 1", "Phương án 1", 100));
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        using HttpResponseMessage second = await SendReviewAsync(app, ticketId, itemId,
            new ReviewRepairItemRequest("WARRANTY", "Lỗi 2", "Phương án 2", 0));

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            var item = await db.RepairTicketItems.SingleAsync();
            Assert.Equal(RepairType.WARRANTY, item.RepairType);
            Assert.Equal("Lỗi 2", item.CheckingResult);
            Assert.Equal("Phương án 2", item.SolutionDescription);
            Assert.Equal(0, item.TotalAmount);
            Assert.Equal(RepairTicketItemStatus.CHECKING, item.Status);
            Assert.Null(item.CustomerApprovedAt);
        });
    }

    [Fact]
    public async Task Missing_ticket_returns_not_found()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        using HttpResponseMessage response = await SendReviewAsync(app, Guid.NewGuid(), Guid.NewGuid(), ValidRequest());
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Missing_or_foreign_item_returns_not_found()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, _) = await CreateRepairAsync(app);
        (Guid otherTicketId, Guid otherItemId) = await CreateRepairAsync(app);

        using HttpResponseMessage missing = await SendReviewAsync(app, ticketId, Guid.NewGuid(), ValidRequest());
        using HttpResponseMessage foreign = await SendReviewAsync(app, ticketId, otherItemId, ValidRequest());

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.NotEqual(ticketId, otherTicketId);
    }

    [Theory]
    [InlineData((int)RepairTicketItemStatus.IN_PROGRESS)]
    [InlineData((int)RepairTicketItemStatus.READY_FOR_PICKUP)]
    [InlineData((int)RepairTicketItemStatus.COMPLETED)]
    [InlineData((int)RepairTicketItemStatus.CANCELLED)]
    public async Task Non_checking_item_cannot_be_reviewed(int statusValue)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        RepairTicketItemStatus status = (RepairTicketItemStatus)statusValue;
        (Guid ticketId, Guid itemId) = await CreateRepairAsync(app, status);

        using HttpResponseMessage response = await SendReviewAsync(app, ticketId, itemId, ValidRequest());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Approved_item_cannot_be_reviewed_again()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId) = await CreateRepairAsync(app);
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            var item = await db.RepairTicketItems.SingleAsync();
            item.CustomerApprovedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();
        });

        using HttpResponseMessage response = await SendReviewAsync(app, ticketId, itemId, ValidRequest());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Theory]
    [InlineData("WARRANTY-OTHER", "result", "solution", 0L)]
    [InlineData("REPAIR", null, "solution", 0L)]
    [InlineData("REPAIR", "   ", "solution", 0L)]
    [InlineData("REPAIR", "result", null, 0L)]
    [InlineData("REPAIR", "result", "   ", 0L)]
    [InlineData("REPAIR", "result", "solution", null)]
    [InlineData("REPAIR", "result", "solution", -1L)]
    public async Task Invalid_quote_values_are_rejected(string? repairType, string? checkingResult,
        string? solutionDescription, long? totalAmount)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId) = await CreateRepairAsync(app);

        using HttpResponseMessage response = await SendReviewAsync(app, ticketId, itemId,
            new ReviewRepairItemRequest(repairType, checkingResult, solutionDescription, totalAmount));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            var item = await db.RepairTicketItems.SingleAsync();
            Assert.Null(item.RepairType);
            Assert.Null(item.CheckingResult);
            Assert.Null(item.SolutionDescription);
            Assert.Null(item.TotalAmount);
        });
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Customer", HttpStatusCode.Forbidden)]
    public async Task Review_requires_staff_or_administrator(string? role, HttpStatusCode expected)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId) = await CreateRepairAsync(app);

        using HttpResponseMessage response = await SendReviewAsync(app, ticketId, itemId, ValidRequest(), role);

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Persistence_failure_rolls_back_review_fields()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId) = await CreateRepairAsync(app);
        DateTimeOffset originalUpdatedAt = await app.WithServiceAsync<AfterSaleDbContext, DateTimeOffset>(
            async db => await db.RepairTickets.Where(ticket => ticket.Id == ticketId)
                .Select(ticket => ticket.UpdatedAt).SingleAsync());
        app.SaveFailure.FailAfterSave = true;

        using HttpResponseMessage response = await SendReviewAsync(app, ticketId, itemId, ValidRequest());

        app.SaveFailure.FailAfterSave = false;
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            var ticket = await db.RepairTickets.SingleAsync();
            var item = await db.RepairTicketItems.SingleAsync();
            Assert.Equal(originalUpdatedAt, ticket.UpdatedAt);
            Assert.Null(item.RepairType);
            Assert.Null(item.CheckingResult);
            Assert.Null(item.SolutionDescription);
            Assert.Null(item.TotalAmount);
        });
    }

    private static ReviewRepairItemRequest ValidRequest()
    {
        return new ReviewRepairItemRequest("REPAIR", "Kiểm tra xong", "Thay linh kiện", 50000);
    }

    private static async Task<(Guid TicketId, Guid ItemId)> CreateRepairAsync(
        AfterSaleLookupTestApp app, RepairTicketItemStatus status = RepairTicketItemStatus.CHECKING)
    {
        Guid ticketId = await app.AddRepairAsync(Guid.NewGuid(), Guid.NewGuid(),
            $"REVIEW-{Guid.NewGuid():N}", status, delivered: false);
        Guid itemId = await app.WithServiceAsync<AfterSaleDbContext, Guid>(async db =>
            await db.RepairTicketItems.Where(item => item.RepairTicketId == ticketId)
                .Select(item => item.Id).SingleAsync());
        return (ticketId, itemId);
    }

    private static Task<HttpResponseMessage> SendReviewAsync(AfterSaleLookupTestApp app,
        Guid ticketId, Guid itemId, ReviewRepairItemRequest request, string? role = "Staff")
    {
        string path = $"{Endpoint}/{ticketId:D}/items/{itemId:D}/review";
        return app.SendAsync(HttpMethod.Put, path, request, role);
    }
}

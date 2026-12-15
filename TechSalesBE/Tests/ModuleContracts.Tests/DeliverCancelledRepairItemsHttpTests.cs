using System.Net;
using System.Text.Json;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Infrastructure.Persistence;
using AfterSaleModule.Infrastructure.Persistence.Models;
using AfterSaleModule.Presentation.DTOs;
using InventoryModule.Domain.Enums;
using InventoryModule.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class DeliverCancelledRepairItemsHttpTests
{
    private const string Endpoint = "/api/after-sale/repairs/management";

    [Fact]
    public async Task Delivers_cancelled_item_and_preserves_cancel_audit_and_zero_fee()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, List<Guid> itemIds) = await CreateTicketAsync(app,
            (RepairTicketItemStatus.CANCELLED, false));
        (string? reason, Guid? actor, DateTimeOffset? cancelledAt) = await GetAuditAsync(app, itemIds[0]);

        using HttpResponseMessage response = await SendAsync(app, ticketId, itemIds);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement data = json.RootElement.GetProperty("data");
        Assert.Equal("CANCELLED", data.GetProperty("ticketStatus").GetString());
        Assert.Single(data.GetProperty("deliveredItems").EnumerateArray());
        Assert.Empty(data.GetProperty("cancelledItemsStillAtShop").EnumerateArray());
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            RepairTicketItemDbModel item = await db.RepairTicketItems.SingleAsync(row => row.Id == itemIds[0]);
            Assert.Equal(RepairTicketItemStatus.CANCELLED, item.Status);
            Assert.Equal(0, item.TotalAmount);
            Assert.Equal(reason, item.CancellationReason);
            Assert.Equal(actor, item.CancelledBy);
            Assert.Equal(cancelledAt, item.CancelledAt);
            Assert.NotNull(item.DeliveredToCustomerAt);
            Assert.Equal(TimeSpan.Zero, item.DeliveredToCustomerAt!.Value.Offset);
        });
    }

    [Fact]
    public async Task Delivers_multiple_cancelled_items_in_one_request()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, List<Guid> itemIds) = await CreateTicketAsync(app,
            (RepairTicketItemStatus.CANCELLED, false),
            (RepairTicketItemStatus.CANCELLED, false));

        using HttpResponseMessage response = await SendAsync(app, ticketId, itemIds);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(2, json.RootElement.GetProperty("data").GetProperty("deliveredItems").GetArrayLength());
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            List<RepairTicketItemDbModel> rows = await db.RepairTicketItems
                .Where(item => item.RepairTicketId == ticketId).ToListAsync();
            Assert.Equal(2, rows.Count);
            Assert.All(rows, row =>
            {
                Assert.Equal(RepairTicketItemStatus.CANCELLED, row.Status);
                Assert.NotNull(row.DeliveredToCustomerAt);
            });
        });
    }

    [Fact]
    public async Task Retry_preserves_original_handover_and_completion_timestamps()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, List<Guid> itemIds) = await CreateTicketAsync(app,
            (RepairTicketItemStatus.CANCELLED, false));
        using HttpResponseMessage first = await SendAsync(app, ticketId, itemIds);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        DateTimeOffset? deliveredAt = await GetDeliveredAtAsync(app, itemIds[0]);
        DateTimeOffset? completedAt = await GetCompletedAtAsync(app, ticketId);

        using HttpResponseMessage retry = await SendAsync(app, ticketId, itemIds);

        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Equal(deliveredAt, await GetDeliveredAtAsync(app, itemIds[0]));
        Assert.Equal(completedAt, await GetCompletedAtAsync(app, ticketId));
    }

    [Fact]
    public async Task Rejects_item_that_belongs_to_another_ticket()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, _) = await CreateTicketAsync(app, (RepairTicketItemStatus.CANCELLED, false));
        (_, List<Guid> otherItemIds) = await CreateTicketAsync(app,
            (RepairTicketItemStatus.CANCELLED, false));

        using HttpResponseMessage response = await SendAsync(app, ticketId, otherItemIds);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Rejects_item_not_in_cancelled_state()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, List<Guid> itemIds) = await CreateTicketAsync(app,
            (RepairTicketItemStatus.CHECKING, false));

        using HttpResponseMessage response = await SendAsync(app, ticketId, itemIds);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(RepairTicketItemStatus.CHECKING, await GetStatusAsync(app, itemIds[0]));
    }

    [Fact]
    public async Task Rejects_empty_or_duplicate_id_list()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, List<Guid> itemIds) = await CreateTicketAsync(app,
            (RepairTicketItemStatus.CANCELLED, false));

        using HttpResponseMessage empty = await SendAsync(app, ticketId, new List<Guid>());
        using HttpResponseMessage duplicate = await SendAsync(app, ticketId,
            new List<Guid> { itemIds[0], itemIds[0] });

        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
        Assert.Null(await GetDeliveredAtAsync(app, itemIds[0]));
    }

    [Fact]
    public async Task Invalid_item_in_request_does_not_deliver_any_selected_item()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, List<Guid> itemIds) = await CreateTicketAsync(app,
            (RepairTicketItemStatus.CANCELLED, false),
            (RepairTicketItemStatus.IN_PROGRESS, false));

        using HttpResponseMessage response = await SendAsync(app, ticketId, itemIds);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Null(await GetDeliveredAtAsync(app, itemIds[0]));
        Assert.Equal(RepairTicketItemStatus.IN_PROGRESS, await GetStatusAsync(app, itemIds[1]));
    }

    [Fact]
    public async Task Leaves_other_items_unchanged()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, List<Guid> itemIds) = await CreateTicketAsync(app,
            (RepairTicketItemStatus.CANCELLED, false),
            (RepairTicketItemStatus.IN_PROGRESS, false));
        DateTimeOffset unchangedAt = await GetUpdatedAtAsync(app, itemIds[1]);

        using HttpResponseMessage response = await SendAsync(app, ticketId,
            new List<Guid> { itemIds[0] });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("IN_PROGRESS", json.RootElement.GetProperty("data")
            .GetProperty("ticketStatus").GetString());
        Assert.Null(await GetCompletedAtAsync(app, ticketId));
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            RepairTicketItemDbModel other = await db.RepairTicketItems
                .SingleAsync(item => item.Id == itemIds[1]);
            Assert.Equal(RepairTicketItemStatus.IN_PROGRESS, other.Status);
            Assert.Null(other.DeliveredToCustomerAt);
            Assert.Equal(unchangedAt, other.UpdatedAt);
        });
    }

    [Fact]
    public async Task Sets_completed_at_and_completed_status_when_last_cancelled_item_is_delivered()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, List<Guid> itemIds) = await CreateTicketAsync(app,
            (RepairTicketItemStatus.CANCELLED, true),
            (RepairTicketItemStatus.CANCELLED, false));

        using HttpResponseMessage response = await SendAsync(app, ticketId,
            new List<Guid> { itemIds[1] });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement data = json.RootElement.GetProperty("data");
        Assert.Equal("CANCELLED", data.GetProperty("ticketStatus").GetString());
        Assert.True(data.GetProperty("completedAt").GetDateTimeOffset() > DateTimeOffset.MinValue);
        Assert.NotNull(await GetCompletedAtAsync(app, ticketId));
    }

    [Fact]
    public async Task Mixed_completed_and_cancelled_items_close_ticket_as_completed()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, List<Guid> itemIds) = await CreateTicketAsync(app,
            (RepairTicketItemStatus.COMPLETED, true),
            (RepairTicketItemStatus.CANCELLED, false));

        using HttpResponseMessage response = await SendAsync(app, ticketId,
            new List<Guid> { itemIds[1] });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement data = json.RootElement.GetProperty("data");
        Assert.Equal("COMPLETED", data.GetProperty("ticketStatus").GetString());
        Assert.NotNull(await GetCompletedAtAsync(app, ticketId));
    }

    [Fact]
    public async Task Failed_persistence_rolls_back_handover()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, List<Guid> itemIds) = await CreateTicketAsync(app,
            (RepairTicketItemStatus.CANCELLED, false));
        app.SaveFailure.FailAfterSave = true;

        using HttpResponseMessage response = await SendAsync(app, ticketId, itemIds);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Null(await GetDeliveredAtAsync(app, itemIds[0]));
        Assert.Null(await GetCompletedAtAsync(app, ticketId));
    }

    [Fact]
    public async Task Lookup_keeps_serial_held_before_handover_and_releases_it_afterward()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        Guid productId = Guid.NewGuid();
        string serial = $"CANCEL-HANDOVER-{Guid.NewGuid():N}";
        Guid orderId = await app.AddSaleAsync(productId, serial);
        await app.AddUnitAsync(productId, serial, ProductUnitStatus.SOLD);
        (Guid ticketId, List<Guid> itemIds) = await CreateTicketAsync(app,
            new List<(RepairTicketItemStatus Status, bool Delivered)>
            {
                (RepairTicketItemStatus.CANCELLED, false)
            }, orderId, productId, serial);

        using HttpResponseMessage before = await LookupAsync(app, productId, serial);
        Assert.False(await GetCanRepairAsync(before));

        using HttpResponseMessage delivered = await SendAsync(app, ticketId, itemIds);
        Assert.Equal(HttpStatusCode.OK, delivered.StatusCode);

        using HttpResponseMessage after = await LookupAsync(app, productId, serial);
        Assert.True(await GetCanRepairAsync(after));
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Customer", HttpStatusCode.Forbidden)]
    public async Task Endpoint_requires_staff_or_administrator(string? role, HttpStatusCode expected)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, List<Guid> itemIds) = await CreateTicketAsync(app,
            (RepairTicketItemStatus.CANCELLED, false));

        using HttpResponseMessage response = await SendAsync(app, ticketId, itemIds, role: role);

        Assert.Equal(expected, response.StatusCode);
        Assert.Null(await GetDeliveredAtAsync(app, itemIds[0]));
    }

    private static async Task<(Guid TicketId, List<Guid> ItemIds)> CreateTicketAsync(
        AfterSaleLookupTestApp app,
        params (RepairTicketItemStatus Status, bool Delivered)[] itemStates)
    {
        return await CreateTicketAsync(app, itemStates.ToList(), null, null, null);
    }

    private static async Task<(Guid TicketId, List<Guid> ItemIds)> CreateTicketAsync(
        AfterSaleLookupTestApp app, List<(RepairTicketItemStatus Status, bool Delivered)> itemStates,
        Guid? orderId, Guid? productId, string? sharedSerial)
    {
        Guid ticketId = Guid.NewGuid();
        List<Guid> itemIds = itemStates.Select(_ => Guid.NewGuid()).ToList();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            RepairTicketDbModel ticket = new RepairTicketDbModel
            {
                Id = ticketId,
                CustomerId = Guid.NewGuid(),
                CreatedBy = Guid.NewGuid(),
                ContactName = "Khách sửa máy",
                ContactPhone = "0901234567",
                CreatedAt = now,
                UpdatedAt = now,
                Items = new List<RepairTicketItemDbModel>()
            };

            for (int index = 0; index < itemStates.Count; index++)
            {
                (RepairTicketItemStatus status, bool delivered) = itemStates[index];
                bool cancelled = status == RepairTicketItemStatus.CANCELLED;
                DateTimeOffset? handedBackAt = delivered ? now : null;
                ticket.Items.Add(new RepairTicketItemDbModel
                {
                    Id = itemIds[index],
                    RepairTicketId = ticketId,
                    OrderId = orderId ?? Guid.NewGuid(),
                    ProductId = productId ?? Guid.NewGuid(),
                    SerialNumber = sharedSerial ?? $"HANDOVER-{Guid.NewGuid():N}",
                    Status = status,
                    ProblemDescription = "Không lên nguồn",
                    ReceivedCondition = "Máy còn nguyên vỏ",
                    RepairType = status == RepairTicketItemStatus.COMPLETED ? RepairType.REPAIR : null,
                    CheckingResult = status == RepairTicketItemStatus.COMPLETED ? "Lỗi nguồn" : null,
                    SolutionDescription = status == RepairTicketItemStatus.COMPLETED ? "Sửa nguồn" : null,
                    TotalAmount = cancelled ? 0 : status == RepairTicketItemStatus.COMPLETED ? 0 : null,
                    CustomerApprovedAt = status == RepairTicketItemStatus.COMPLETED ? now : null,
                    CustomerApprovalRecordedBy = status == RepairTicketItemStatus.COMPLETED ? Guid.NewGuid() : null,
                    RepairFinishedAt = status == RepairTicketItemStatus.COMPLETED ? now : null,
                    DeliveredToCustomerAt = handedBackAt,
                    CancellationReason = cancelled ? "Khách không tiếp tục sửa" : null,
                    CancelledBy = cancelled ? Guid.NewGuid() : null,
                    CancelledAt = cancelled ? now : null,
                    UpdatedAt = now
                });
            }

            db.RepairTickets.Add(ticket);
            await db.SaveChangesAsync();
        });

        return (ticketId, itemIds);
    }

    private static Task<HttpResponseMessage> SendAsync(AfterSaleLookupTestApp app,
        Guid ticketId, List<Guid> itemIds, string? role = "Staff")
    {
        DeliverCancelledRepairItemsRequest request = new DeliverCancelledRepairItemsRequest(itemIds);
        return app.SendAsync(HttpMethod.Post,
            $"{Endpoint}/{ticketId:D}/items/deliver-cancelled", request, role);
    }

    private static Task<HttpResponseMessage> LookupAsync(AfterSaleLookupTestApp app,
        Guid productId, string serial)
    {
        return app.GetAsync($"serialNumber={Uri.EscapeDataString(serial)}&productId={productId:D}");
    }

    private static async Task<bool> GetCanRepairAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("data").GetProperty("items")[0]
            .GetProperty("canRepair").GetBoolean();
    }

    private static Task<RepairTicketItemStatus> GetStatusAsync(AfterSaleLookupTestApp app, Guid itemId)
    {
        return app.WithServiceAsync<AfterSaleDbContext, RepairTicketItemStatus>(async db =>
            await db.RepairTicketItems.Where(item => item.Id == itemId)
                .Select(item => item.Status).SingleAsync());
    }

    private static Task<DateTimeOffset?> GetDeliveredAtAsync(AfterSaleLookupTestApp app, Guid itemId)
    {
        return app.WithServiceAsync<AfterSaleDbContext, DateTimeOffset?>(async db =>
            await db.RepairTicketItems.Where(item => item.Id == itemId)
                .Select(item => item.DeliveredToCustomerAt).SingleAsync());
    }

    private static Task<DateTimeOffset?> GetCompletedAtAsync(AfterSaleLookupTestApp app, Guid ticketId)
    {
        return app.WithServiceAsync<AfterSaleDbContext, DateTimeOffset?>(async db =>
            await db.RepairTickets.Where(ticket => ticket.Id == ticketId)
                .Select(ticket => ticket.CompletedAt).SingleAsync());
    }

    private static Task<DateTimeOffset> GetUpdatedAtAsync(AfterSaleLookupTestApp app, Guid itemId)
    {
        return app.WithServiceAsync<AfterSaleDbContext, DateTimeOffset>(async db =>
            await db.RepairTicketItems.Where(item => item.Id == itemId)
                .Select(item => item.UpdatedAt).SingleAsync());
    }

    private static Task<(string? Reason, Guid? Actor, DateTimeOffset? CancelledAt)> GetAuditAsync(
        AfterSaleLookupTestApp app, Guid itemId)
    {
        return app.WithServiceAsync<AfterSaleDbContext,
            (string? Reason, Guid? Actor, DateTimeOffset? CancelledAt)>(async db =>
            await db.RepairTicketItems.Where(item => item.Id == itemId)
                .Select(item => new ValueTuple<string?, Guid?, DateTimeOffset?>(
                    item.CancellationReason, item.CancelledBy, item.CancelledAt)).SingleAsync());
    }
}

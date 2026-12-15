using System.Net;
using System.Text.Json;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Infrastructure.Persistence;
using AfterSaleModule.Infrastructure.Persistence.Models;
using AfterSaleModule.Presentation.DTOs;
using InventoryModule.Domain.Enums;
using InventoryModule.Infrastructure.Persistence;
using InventoryModule.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class CancelRepairItemHttpTests
{
    private const string Endpoint = "/api/after-sale/repairs/management";

    [Fact]
    public async Task Cancels_checking_item_and_records_audit_without_returning_it()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId, _, _) = await CreateRepairAsync(app);

        using HttpResponseMessage response = await SendCancelAsync(app, ticketId, itemId,
            "Khách không tiếp tục sửa", returnedToCustomer: false);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement data = json.RootElement.GetProperty("data");
        Assert.Equal(itemId, data.GetProperty("repairTicketItemId").GetGuid());
        Assert.Equal("CANCELLED", data.GetProperty("itemStatus").GetString());
        Assert.Equal(0, data.GetProperty("totalAmount").GetInt64());
        Assert.True(data.GetProperty("deliveredToCustomerAt").ValueKind == JsonValueKind.Null);

        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            RepairTicketItemDbModel item = await db.RepairTicketItems.SingleAsync(row => row.Id == itemId);
            Assert.Equal(RepairTicketItemStatus.CANCELLED, item.Status);
            Assert.Equal(0, item.TotalAmount);
            Assert.Equal("Khách không tiếp tục sửa", item.CancellationReason);
            Assert.NotNull(item.CancelledBy);
            Assert.NotNull(item.CancelledAt);
            Assert.Null(item.DeliveredToCustomerAt);
        });
    }

    [Fact]
    public async Task Cancellation_can_record_physical_return_with_server_timestamp()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId, _, _) = await CreateRepairAsync(app);

        using HttpResponseMessage response = await SendCancelAsync(app, ticketId, itemId,
            "Khách nhận lại máy", returnedToCustomer: true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        DateTimeOffset deliveredAt = json.RootElement.GetProperty("data")
            .GetProperty("deliveredToCustomerAt").GetDateTimeOffset();
        Assert.Equal(TimeSpan.Zero, deliveredAt.Offset);
        Assert.Equal(deliveredAt, await GetDeliveredAtAsync(app, itemId));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Empty_cancellation_reason_is_rejected(string? reason)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId, _, _) = await CreateRepairAsync(app);

        using HttpResponseMessage response = await SendCancelAsync(app, ticketId, itemId,
            reason, returnedToCustomer: false);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(RepairTicketItemStatus.CHECKING, await GetStatusAsync(app, itemId));
    }

    [Fact]
    public async Task Rejects_cancelling_an_item_that_was_approved()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId, _, _) = await CreateRepairAsync(app, approved: true);

        using HttpResponseMessage response = await SendCancelAsync(app, ticketId, itemId,
            "Hủy", returnedToCustomer: false);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(RepairTicketItemStatus.CHECKING, await GetStatusAsync(app, itemId));
    }

    [Theory]
    [InlineData((int)RepairTicketItemStatus.IN_PROGRESS)]
    [InlineData((int)RepairTicketItemStatus.READY_FOR_PICKUP)]
    [InlineData((int)RepairTicketItemStatus.COMPLETED)]
    public async Task Rejects_cancelling_after_repair_has_started_or_finished(int statusValue)
    {
        RepairTicketItemStatus status = (RepairTicketItemStatus)statusValue;
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId, _, _) = await CreateRepairAsync(app, status);

        using HttpResponseMessage response = await SendCancelAsync(app, ticketId, itemId,
            "Hủy", returnedToCustomer: false);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(status, await GetStatusAsync(app, itemId));
    }

    [Fact]
    public async Task Item_from_another_ticket_is_not_found()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid firstTicketId, _, _, _) = await CreateRepairAsync(app);
        (_, Guid otherItemId, _, _) = await CreateRepairAsync(app);

        using HttpResponseMessage response = await SendCancelAsync(app, firstTicketId, otherItemId,
            "Hủy", returnedToCustomer: false);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Retry_with_same_reason_preserves_audit_and_delivery_values()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId, _, _) = await CreateRepairAsync(app);
        Guid actorId = Guid.NewGuid();
        using HttpResponseMessage first = await SendCancelAsync(app, ticketId, itemId,
            "Hủy do khách yêu cầu", returnedToCustomer: true, actorId: actorId);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        (DateTimeOffset? cancelledAt, Guid? cancelledBy, DateTimeOffset? deliveredAt) =
            await GetAuditAsync(app, itemId);

        using HttpResponseMessage retry = await SendCancelAsync(app, ticketId, itemId,
            "  Hủy do khách yêu cầu  ", returnedToCustomer: false, actorId: Guid.NewGuid());

        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        (DateTimeOffset? retryCancelledAt, Guid? retryCancelledBy, DateTimeOffset? retryDeliveredAt) =
            await GetAuditAsync(app, itemId);
        Assert.Equal(cancelledAt, retryCancelledAt);
        Assert.Equal(actorId, retryCancelledBy);
        Assert.Equal(cancelledBy, retryCancelledBy);
        Assert.Equal(deliveredAt, retryDeliveredAt);
    }

    [Fact]
    public async Task Retry_with_different_reason_returns_conflict_without_overwriting_audit()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId, _, _) = await CreateRepairAsync(app);
        using HttpResponseMessage first = await SendCancelAsync(app, ticketId, itemId,
            "Lý do ban đầu", returnedToCustomer: false);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        (DateTimeOffset? cancelledAt, Guid? cancelledBy, _) = await GetAuditAsync(app, itemId);

        using HttpResponseMessage retry = await SendCancelAsync(app, ticketId, itemId,
            "Lý do khác", returnedToCustomer: true);

        Assert.Equal(HttpStatusCode.Conflict, retry.StatusCode);
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            RepairTicketItemDbModel item = await db.RepairTicketItems.SingleAsync(row => row.Id == itemId);
            Assert.Equal("Lý do ban đầu", item.CancellationReason);
            Assert.Equal(cancelledAt, item.CancelledAt);
            Assert.Equal(cancelledBy, item.CancelledBy);
            Assert.Null(item.DeliveredToCustomerAt);
        });
    }

    [Fact]
    public async Task Cancelled_item_not_returned_remains_held_by_serial_lookup()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        Guid productId = Guid.NewGuid();
        string serial = $"CANCEL-{Guid.NewGuid():N}";
        Guid orderId = await app.AddSaleAsync(productId, serial);
        await app.AddUnitAsync(productId, serial, ProductUnitStatus.SOLD);
        (Guid ticketId, Guid itemId, _, _) = await CreateRepairAsync(app,
            orderId: orderId, productId: productId, serial: serial);

        using HttpResponseMessage cancel = await SendCancelAsync(app, ticketId, itemId,
            "Máy còn ở cửa hàng", returnedToCustomer: false);
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);

        using HttpResponseMessage lookup = await app.GetAsync(
            $"serialNumber={Uri.EscapeDataString(serial)}&productId={productId:D}");
        Assert.Equal(HttpStatusCode.OK, lookup.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await lookup.Content.ReadAsStringAsync());
        JsonElement item = json.RootElement.GetProperty("data").GetProperty("items")[0];
        Assert.False(item.GetProperty("canRepair").GetBoolean());
        Assert.Equal("AFTERSALE.SERIAL_HELD_BY_TICKET", item.GetProperty("blockingCode").GetString());
    }

    [Fact]
    public async Task Other_items_in_ticket_are_not_changed()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId, Guid otherItemId, _) = await CreateRepairAsync(app,
            includeOtherItem: true);
        (RepairTicketItemStatus status, long? amount, DateTimeOffset updatedAt) =
            await GetOtherItemAsync(app, otherItemId);

        using HttpResponseMessage response = await SendCancelAsync(app, ticketId, itemId,
            "Hủy riêng thiết bị này", returnedToCustomer: false);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        (RepairTicketItemStatus afterStatus, long? afterAmount, DateTimeOffset afterUpdatedAt) =
            await GetOtherItemAsync(app, otherItemId);
        Assert.Equal(status, afterStatus);
        Assert.Equal(amount, afterAmount);
        Assert.Equal(updatedAt, afterUpdatedAt);
    }

    [Fact]
    public async Task Failed_persistence_rolls_back_cancellation()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId, _, _) = await CreateRepairAsync(app);
        app.SaveFailure.FailAfterSave = true;

        using HttpResponseMessage response = await SendCancelAsync(app, ticketId, itemId,
            "Hủy", returnedToCustomer: false);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            RepairTicketItemDbModel item = await db.RepairTicketItems.SingleAsync(row => row.Id == itemId);
            Assert.Equal(RepairTicketItemStatus.CHECKING, item.Status);
            Assert.Null(item.CancellationReason);
            Assert.Null(item.CancelledBy);
            Assert.Null(item.CancelledAt);
        });
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Customer", HttpStatusCode.Forbidden)]
    public async Task Cancellation_requires_staff_or_administrator(string? role, HttpStatusCode expected)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, Guid itemId, _, _) = await CreateRepairAsync(app);

        using HttpResponseMessage response = await SendCancelAsync(app, ticketId, itemId,
            "Hủy", returnedToCustomer: false, role: role);

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal(RepairTicketItemStatus.CHECKING, await GetStatusAsync(app, itemId));
    }

    private static async Task<(Guid TicketId, Guid ItemId, Guid OtherItemId, Guid ProductId)> CreateRepairAsync(
        AfterSaleLookupTestApp app, RepairTicketItemStatus status = RepairTicketItemStatus.CHECKING,
        bool approved = false, bool includeOtherItem = false, Guid? orderId = null,
        Guid? productId = null, string? serial = null)
    {
        Guid ticketId = Guid.NewGuid();
        Guid itemId = Guid.NewGuid();
        Guid otherItemId = Guid.NewGuid();
        Guid actualProductId = productId ?? Guid.NewGuid();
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
                Items = new List<RepairTicketItemDbModel>
                {
                    NewItem(itemId, ticketId, orderId ?? Guid.NewGuid(), actualProductId,
                        serial ?? $"CANCEL-{Guid.NewGuid():N}", status, approved, now)
                }
            };
            if (includeOtherItem)
            {
                ticket.Items.Add(NewItem(otherItemId, ticketId, Guid.NewGuid(), Guid.NewGuid(),
                    $"OTHER-{Guid.NewGuid():N}", RepairTicketItemStatus.IN_PROGRESS, true, now));
            }
            db.RepairTickets.Add(ticket);
            await db.SaveChangesAsync();
        });
        return (ticketId, itemId, otherItemId, actualProductId);
    }

    private static RepairTicketItemDbModel NewItem(Guid itemId, Guid ticketId, Guid orderId,
        Guid productId, string serial, RepairTicketItemStatus status, bool approved, DateTimeOffset now)
    {
        bool isStarted = status == RepairTicketItemStatus.IN_PROGRESS
            || status == RepairTicketItemStatus.READY_FOR_PICKUP
            || status == RepairTicketItemStatus.COMPLETED;
        return new RepairTicketItemDbModel
        {
            Id = itemId,
            RepairTicketId = ticketId,
            OrderId = orderId,
            ProductId = productId,
            SerialNumber = serial,
            Status = status,
            ProblemDescription = "Không lên nguồn",
            ReceivedCondition = "Máy còn nguyên vỏ",
            RepairType = approved || isStarted ? RepairType.REPAIR : null,
            CheckingResult = approved || isStarted ? "Lỗi nguồn" : null,
            SolutionDescription = approved || isStarted ? "Thay cụm nguồn" : null,
            TotalAmount = approved || isStarted ? 50000 : null,
            CustomerApprovedAt = approved || isStarted ? now : null,
            CustomerApprovalRecordedBy = approved || isStarted ? Guid.NewGuid() : null,
            RepairFinishedAt = status == RepairTicketItemStatus.READY_FOR_PICKUP
                || status == RepairTicketItemStatus.COMPLETED ? now : null,
            DeliveredToCustomerAt = status == RepairTicketItemStatus.COMPLETED ? now : null,
            UpdatedAt = now
        };
    }

    private static Task<HttpResponseMessage> SendCancelAsync(AfterSaleLookupTestApp app,
        Guid ticketId, Guid itemId, string? reason, bool returnedToCustomer,
        Guid? actorId = null, string? role = "Staff")
    {
        CancelRepairItemRequest request = new CancelRepairItemRequest(reason, returnedToCustomer);
        return app.SendAsync(HttpMethod.Put,
            $"{Endpoint}/{ticketId:D}/items/{itemId:D}/cancel", request, role, actorId);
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

    private static Task<(DateTimeOffset? CancelledAt, Guid? CancelledBy, DateTimeOffset? DeliveredAt)>
        GetAuditAsync(AfterSaleLookupTestApp app, Guid itemId)
    {
        return app.WithServiceAsync<AfterSaleDbContext,
            (DateTimeOffset? CancelledAt, Guid? CancelledBy, DateTimeOffset? DeliveredAt)>(async db =>
            await db.RepairTicketItems.Where(item => item.Id == itemId)
                .Select(item => new ValueTuple<DateTimeOffset?, Guid?, DateTimeOffset?>(
                    item.CancelledAt, item.CancelledBy, item.DeliveredToCustomerAt)).SingleAsync());
    }

    private static Task<(RepairTicketItemStatus Status, long? Amount, DateTimeOffset UpdatedAt)>
        GetOtherItemAsync(AfterSaleLookupTestApp app, Guid itemId)
    {
        return app.WithServiceAsync<AfterSaleDbContext,
            (RepairTicketItemStatus Status, long? Amount, DateTimeOffset UpdatedAt)>(async db =>
            await db.RepairTicketItems.Where(item => item.Id == itemId)
                .Select(item => new ValueTuple<RepairTicketItemStatus, long?, DateTimeOffset>(
                    item.Status, item.TotalAmount, item.UpdatedAt)).SingleAsync());
    }
}

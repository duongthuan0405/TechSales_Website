using System.Net;
using System.Text.Json;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Infrastructure.Persistence;
using AfterSaleModule.Infrastructure.Persistence.Models;
using AfterSaleModule.Presentation.DTOs;
using InventoryModule.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class DeliverRepairItemsHttpTests
{
    private const string Endpoint = "/api/after-sale/repairs/management";

    [Fact]
    public async Task Delivers_all_free_items_and_completes_ticket()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, List<Guid> itemIds) = await CreateTicketAsync(app,
            new List<RepairTicketItemStatus> { RepairTicketItemStatus.READY_FOR_PICKUP });

        using HttpResponseMessage response = await SendDeliveryAsync(app, ticketId, itemIds);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement data = json.RootElement.GetProperty("data");
        Assert.Equal("COMPLETED", data.GetProperty("ticketStatus").GetString());
        Assert.Single(data.GetProperty("deliveredItems").EnumerateArray());
        Assert.Empty(data.GetProperty("itemsStillAtShop").EnumerateArray());
        Assert.True(data.GetProperty("completedAt").GetDateTimeOffset() > DateTimeOffset.MinValue);
        await AssertDeliveredAsync(app, itemIds[0]);
    }

    [Fact]
    public async Task Allows_partial_delivery_while_another_item_is_in_progress()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, List<Guid> itemIds) = await CreateTicketAsync(app,
            new List<RepairTicketItemStatus>
            {
                RepairTicketItemStatus.READY_FOR_PICKUP,
                RepairTicketItemStatus.IN_PROGRESS
            });
        DateTimeOffset unchangedItemUpdatedAt = await app.WithServiceAsync<AfterSaleDbContext, DateTimeOffset>(
            async db => await db.RepairTicketItems.Where(item => item.Id == itemIds[1])
                .Select(item => item.UpdatedAt).SingleAsync());

        using HttpResponseMessage response = await SendDeliveryAsync(app, ticketId,
            new List<Guid> { itemIds[0] });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement data = json.RootElement.GetProperty("data");
        Assert.Equal("IN_PROGRESS", data.GetProperty("ticketStatus").GetString());
        Assert.Single(data.GetProperty("itemsStillAtShop").EnumerateArray());
        Assert.Equal(itemIds[1], data.GetProperty("itemsStillAtShop")[0]
            .GetProperty("repairTicketItemId").GetGuid());
        Assert.True(data.GetProperty("completedAt").ValueKind == JsonValueKind.Null);
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            RepairTicketItemDbModel deliveredItem = await db.RepairTicketItems
                .SingleAsync(item => item.Id == itemIds[0]);
            RepairTicketItemDbModel unchangedItem = await db.RepairTicketItems
                .SingleAsync(item => item.Id == itemIds[1]);
            Assert.Equal(RepairTicketItemStatus.COMPLETED, deliveredItem.Status);
            Assert.NotNull(deliveredItem.DeliveredToCustomerAt);
            Assert.Equal(RepairTicketItemStatus.IN_PROGRESS, unchangedItem.Status);
            Assert.Null(unchangedItem.DeliveredToCustomerAt);
            Assert.Equal(unchangedItemUpdatedAt, unchangedItem.UpdatedAt);
            RepairTicketDbModel ticket = await db.RepairTickets.SingleAsync(row => row.Id == ticketId);
            Assert.Null(ticket.CompletedAt);
        });
        Assert.Equal(RepairTicketItemStatus.IN_PROGRESS, await GetStatusAsync(app, itemIds[1]));
    }

    [Fact]
    public async Task Rejects_ticket_with_unfinalized_billing()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, List<Guid> itemIds) = await CreateTicketAsync(app,
            new List<RepairTicketItemStatus> { RepairTicketItemStatus.READY_FOR_PICKUP }, amount: null);

        using HttpResponseMessage response = await SendDeliveryAsync(app, ticketId, itemIds);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(RepairTicketItemStatus.READY_FOR_PICKUP, await GetStatusAsync(app, itemIds[0]));
        Assert.Null(await GetDeliveredAtAsync(app, itemIds[0]));
    }

    [Fact]
    public async Task Rejects_ticket_with_positive_total()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, List<Guid> itemIds) = await CreateTicketAsync(app,
            new List<RepairTicketItemStatus> { RepairTicketItemStatus.READY_FOR_PICKUP }, amount: 1);

        using HttpResponseMessage response = await SendDeliveryAsync(app, ticketId, itemIds);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Null(await GetDeliveredAtAsync(app, itemIds[0]));
    }

    [Fact]
    public async Task Rejects_item_that_is_not_ready_for_pickup()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, List<Guid> itemIds) = await CreateTicketAsync(app,
            new List<RepairTicketItemStatus> { RepairTicketItemStatus.CHECKING });

        using HttpResponseMessage response = await SendDeliveryAsync(app, ticketId, itemIds);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(RepairTicketItemStatus.CHECKING, await GetStatusAsync(app, itemIds[0]));
    }

    [Fact]
    public async Task Rejects_item_from_another_ticket()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid firstTicketId, _) = await CreateTicketAsync(app,
            new List<RepairTicketItemStatus> { RepairTicketItemStatus.READY_FOR_PICKUP });
        (_, List<Guid> otherItemIds) = await CreateTicketAsync(app,
            new List<RepairTicketItemStatus> { RepairTicketItemStatus.READY_FOR_PICKUP });

        using HttpResponseMessage response = await SendDeliveryAsync(app, firstTicketId, otherItemIds);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Rejects_empty_or_duplicate_item_id_list()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, List<Guid> itemIds) = await CreateTicketAsync(app,
            new List<RepairTicketItemStatus> { RepairTicketItemStatus.READY_FOR_PICKUP });

        using HttpResponseMessage empty = await SendDeliveryAsync(app, ticketId, new List<Guid>());
        using HttpResponseMessage duplicate = await SendDeliveryAsync(app, ticketId,
            new List<Guid> { itemIds[0], itemIds[0] });

        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
        Assert.Equal(RepairTicketItemStatus.READY_FOR_PICKUP, await GetStatusAsync(app, itemIds[0]));
    }

    [Fact]
    public async Task Invalid_item_in_batch_does_not_partially_deliver_other_items()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, List<Guid> itemIds) = await CreateTicketAsync(app,
            new List<RepairTicketItemStatus>
            {
                RepairTicketItemStatus.READY_FOR_PICKUP,
                RepairTicketItemStatus.IN_PROGRESS
            });

        using HttpResponseMessage response = await SendDeliveryAsync(app, ticketId, itemIds);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(RepairTicketItemStatus.READY_FOR_PICKUP, await GetStatusAsync(app, itemIds[0]));
        Assert.Equal(RepairTicketItemStatus.IN_PROGRESS, await GetStatusAsync(app, itemIds[1]));
        Assert.Null(await GetDeliveredAtAsync(app, itemIds[0]));
    }

    [Fact]
    public async Task Repeated_request_preserves_delivery_and_completion_timestamps()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, List<Guid> itemIds) = await CreateTicketAsync(app,
            new List<RepairTicketItemStatus> { RepairTicketItemStatus.READY_FOR_PICKUP });
        using HttpResponseMessage first = await SendDeliveryAsync(app, ticketId, itemIds);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        DateTimeOffset? deliveredAtValue = await GetDeliveredAtAsync(app, itemIds[0]);
        DateTimeOffset? completedAtValue = await GetCompletedAtAsync(app, ticketId);
        Assert.True(deliveredAtValue.HasValue);
        Assert.True(completedAtValue.HasValue);
        DateTimeOffset deliveredAt = deliveredAtValue.Value;
        DateTimeOffset completedAt = completedAtValue.Value;

        using HttpResponseMessage second = await SendDeliveryAsync(app, ticketId, itemIds);

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(deliveredAt, await GetDeliveredAtAsync(app, itemIds[0]));
        Assert.Equal(completedAt, await GetCompletedAtAsync(app, ticketId));
    }

    [Fact]
    public async Task Sets_completed_at_only_after_every_item_is_delivered()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, List<Guid> itemIds) = await CreateTicketAsync(app,
            new List<RepairTicketItemStatus>
            {
                RepairTicketItemStatus.READY_FOR_PICKUP,
                RepairTicketItemStatus.READY_FOR_PICKUP
            });

        using HttpResponseMessage first = await SendDeliveryAsync(app, ticketId,
            new List<Guid> { itemIds[0] });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Null(await GetCompletedAtAsync(app, ticketId));

        using HttpResponseMessage second = await SendDeliveryAsync(app, ticketId,
            new List<Guid> { itemIds[1] });

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        DateTimeOffset? completedAt = await GetCompletedAtAsync(app, ticketId);
        Assert.NotNull(completedAt);
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            RepairTicketDbModel ticket = await db.RepairTickets.SingleAsync(row => row.Id == ticketId);
            Assert.Equal(completedAt, ticket.CompletedAt);
            List<RepairTicketItemDbModel> items = await db.RepairTicketItems
                .Where(item => item.RepairTicketId == ticketId).ToListAsync();
            Assert.All(items, item =>
            {
                Assert.Equal(RepairTicketItemStatus.COMPLETED, item.Status);
                Assert.NotNull(item.DeliveredToCustomerAt);
            });
        });
    }

    [Fact]
    public async Task Delivery_does_not_change_inventory()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, List<Guid> itemIds) = await CreateTicketAsync(app,
            new List<RepairTicketItemStatus> { RepairTicketItemStatus.READY_FOR_PICKUP });
        int countBefore = await app.WithServiceAsync<InventoryDbContext, int>(
            async db => await db.ProductUnits.CountAsync());

        using HttpResponseMessage response = await SendDeliveryAsync(app, ticketId, itemIds);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        int countAfter = await app.WithServiceAsync<InventoryDbContext, int>(
            async db => await db.ProductUnits.CountAsync());
        Assert.Equal(countBefore, countAfter);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Customer", HttpStatusCode.Forbidden)]
    public async Task Delivery_requires_staff_or_administrator(string? role, HttpStatusCode expected)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        (Guid ticketId, List<Guid> itemIds) = await CreateTicketAsync(app,
            new List<RepairTicketItemStatus> { RepairTicketItemStatus.READY_FOR_PICKUP });

        using HttpResponseMessage response = await SendDeliveryAsync(app, ticketId, itemIds, role);

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal(RepairTicketItemStatus.READY_FOR_PICKUP, await GetStatusAsync(app, itemIds[0]));
    }

    private static async Task<(Guid TicketId, List<Guid> ItemIds)> CreateTicketAsync(
        AfterSaleLookupTestApp app, List<RepairTicketItemStatus> statuses, long? amount = 0)
    {
        Guid ticketId = Guid.NewGuid();
        List<Guid> itemIds = statuses.Select(_ => Guid.NewGuid()).ToList();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            RepairTicketDbModel ticket = new RepairTicketDbModel
            {
                Id = ticketId,
                CustomerId = Guid.NewGuid(),
                CreatedBy = Guid.NewGuid(),
                ContactName = "Khách hàng",
                ContactPhone = "0901234567",
                CreatedAt = now,
                UpdatedAt = now,
                Items = new List<RepairTicketItemDbModel>()
            };
            for (int index = 0; index < statuses.Count; index++)
            {
                bool isCancelled = statuses[index] == RepairTicketItemStatus.CANCELLED;
                ticket.Items.Add(new RepairTicketItemDbModel
                {
                    Id = itemIds[index],
                    RepairTicketId = ticketId,
                    OrderId = Guid.NewGuid(),
                    ProductId = Guid.NewGuid(),
                    SerialNumber = $"DELIVER-{Guid.NewGuid():N}",
                    Status = statuses[index],
                    ProblemDescription = "Không lên nguồn",
                    ReceivedCondition = "Ngoại hình bình thường",
                    RepairType = isCancelled ? null : amount == 0 ? RepairType.WARRANTY : RepairType.REPAIR,
                    CheckingResult = isCancelled ? null : "Lỗi nguồn",
                    SolutionDescription = isCancelled ? null : "Vệ sinh và kiểm tra",
                    TotalAmount = isCancelled ? 0 : amount,
                    CustomerApprovedAt = isCancelled ? null : now,
                    CustomerApprovalRecordedBy = isCancelled ? null : Guid.NewGuid(),
                    RepairFinishedAt = statuses[index] == RepairTicketItemStatus.READY_FOR_PICKUP
                        ? now : null,
                    UpdatedAt = now
                });
            }
            db.RepairTickets.Add(ticket);
            await db.SaveChangesAsync();
        });
        return (ticketId, itemIds);
    }

    private static Task<HttpResponseMessage> SendDeliveryAsync(AfterSaleLookupTestApp app,
        Guid ticketId, List<Guid> itemIds, string? role = "Staff")
    {
        DeliverRepairItemsRequest request = new DeliverRepairItemsRequest(itemIds);
        return app.SendAsync(HttpMethod.Post, $"{Endpoint}/{ticketId:D}/items/deliver", request, role);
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

    private static async Task AssertDeliveredAsync(AfterSaleLookupTestApp app, Guid itemId)
    {
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            RepairTicketItemDbModel item = await db.RepairTicketItems.SingleAsync(stored => stored.Id == itemId);
            Assert.Equal(RepairTicketItemStatus.COMPLETED, item.Status);
            Assert.NotNull(item.DeliveredToCustomerAt);
            Assert.NotNull(item.RepairFinishedAt);
            Assert.Equal(0, item.TotalAmount);
        });
    }
}

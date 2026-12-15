using System.Net;
using System.Text.Json;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Infrastructure.Persistence;
using AfterSaleModule.Infrastructure.Persistence.Models;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class GetRepairTicketsHttpTests
{
    private const string Management = "/api/after-sale/repairs/management";
    private const string Mine = "/api/after-sale/repairs/my";
    private static readonly Guid CustomerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly DateTimeOffset CreatedAt = new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);

    private sealed record ItemSeed(string Serial, RepairTicketItemStatus Status, DateTimeOffset? DeliveredAt,
        long? Amount = null, string? CheckingResult = null, string? Solution = null,
        DateTimeOffset? ApprovedAt = null, Guid? ApprovedBy = null);

    private static async Task<Guid> AddTicketAsync(AfterSaleLookupTestApp app, Guid customerId,
        DateTimeOffset createdAt, List<ItemSeed> items)
    {
        Guid ticketId = Guid.NewGuid();
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            RepairTicketDbModel ticket = new RepairTicketDbModel
            {
                Id = ticketId,
                CustomerId = customerId,
                ContactName = "Người nhận máy",
                ContactPhone = "0901234567",
                ContactNote = "Ghi chú liên hệ",
                CreatedBy = Guid.NewGuid(),
                Note = "Ghi chú phiếu",
                CreatedAt = createdAt,
                UpdatedAt = createdAt,
                Items = items.Select(seed => new RepairTicketItemDbModel
                {
                    Id = Guid.NewGuid(),
                    RepairTicketId = ticketId,
                    OrderId = Guid.NewGuid(),
                    ProductId = Guid.NewGuid(),
                    SerialNumber = seed.Serial,
                    Status = seed.Status,
                    ProblemDescription = "Không khởi động",
                    ReceivedCondition = "Ngoại quan tốt",
                    RepairType = RepairType.REPAIR,
                    CheckingResult = seed.CheckingResult,
                    SolutionDescription = seed.Solution,
                    TotalAmount = seed.Amount,
                    CustomerApprovedAt = seed.ApprovedAt,
                    CustomerApprovalRecordedBy = seed.ApprovedBy,
                    DeliveredToCustomerAt = seed.DeliveredAt,
                    UpdatedAt = createdAt
                }).ToList()
            };
            db.RepairTickets.Add(ticket);
            await db.SaveChangesAsync();
        });
        return ticketId;
    }

    private static async Task<JsonElement> GetDataAsync(AfterSaleLookupTestApp app, string path,
        string role = "Staff", Guid? actor = null)
    {
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Get, path, role: role, actor: actor);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("data").Clone();
    }

    [Fact]
    public async Task Management_list_filters_before_count_and_paging_with_stable_order()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        Guid checkingA = await AddTicketAsync(app, CustomerId, CreatedAt,
            new List<ItemSeed> { new ItemSeed("CHK-1", RepairTicketItemStatus.CHECKING, null) });
        Guid checkingB = await AddTicketAsync(app, CustomerId, CreatedAt,
            new List<ItemSeed> { new ItemSeed("CHK-2", RepairTicketItemStatus.CHECKING, null) });
        Guid olderTicketId = await AddTicketAsync(app, CustomerId, CreatedAt.AddDays(-1),
            new List<ItemSeed> { new ItemSeed("READY-1", RepairTicketItemStatus.READY_FOR_PICKUP, null) });

        JsonElement all = await GetDataAsync(app, Management + "?pageSize=3");
        Assert.Equal(3, all.GetProperty("totalCount").GetInt32());
        Assert.Equal(olderTicketId, all.GetProperty("items")[2].GetProperty("id").GetGuid());

        JsonElement page = await GetDataAsync(app, Management + "?status=CHECKING&pageNumber=1&pageSize=1");
        Assert.Equal(2, page.GetProperty("totalCount").GetInt32());
        Guid firstCheckingId = new List<Guid> { checkingA, checkingB }.OrderBy(id => id).First();
        Assert.Equal(firstCheckingId, page.GetProperty("items")[0].GetProperty("id").GetGuid());

        JsonElement second = await GetDataAsync(app, Management + "?status=CHECKING&pageNumber=2&pageSize=1");
        Guid secondCheckingId = new List<Guid> { checkingA, checkingB }.OrderBy(id => id).Last();
        Assert.Equal(secondCheckingId, second.GetProperty("items")[0].GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Item_filter_keeps_aggregate_status_from_all_ticket_items()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        Guid id = await AddTicketAsync(app, CustomerId, CreatedAt, new List<ItemSeed>
        {
            new ItemSeed("DONE-1", RepairTicketItemStatus.COMPLETED, CreatedAt),
            new ItemSeed("WAIT-2", RepairTicketItemStatus.CANCELLED, null)
        });
        Guid readyAndCancelledId = await AddTicketAsync(app, CustomerId, CreatedAt.AddMinutes(-1), new List<ItemSeed>
        {
            new ItemSeed("READY-3", RepairTicketItemStatus.READY_FOR_PICKUP, null),
            new ItemSeed("WAIT-4", RepairTicketItemStatus.CANCELLED, null)
        });
        Guid completedAndReadyId = await AddTicketAsync(app, CustomerId, CreatedAt.AddMinutes(-2), new List<ItemSeed>
        {
            new ItemSeed("DONE-5", RepairTicketItemStatus.COMPLETED, CreatedAt),
            new ItemSeed("READY-6", RepairTicketItemStatus.READY_FOR_PICKUP, null)
        });

        JsonElement data = await GetDataAsync(app,
            Management + "?status=READY_FOR_PICKUP&itemStatus=CANCELLED&serialNumber=WAIT-2");
        Assert.Equal(1, data.GetProperty("totalCount").GetInt32());
        JsonElement row = data.GetProperty("items")[0];
        Assert.Equal(id, row.GetProperty("id").GetGuid());
        Assert.Equal("READY_FOR_PICKUP", row.GetProperty("status").GetString());
        Assert.Equal(2, row.GetProperty("items").GetArrayLength());

        JsonElement readyTickets = await GetDataAsync(app, Management + "?status=READY_FOR_PICKUP");
        Assert.Equal(3, readyTickets.GetProperty("totalCount").GetInt32());
        Dictionary<Guid, string> statuses = readyTickets.GetProperty("items").EnumerateArray()
            .ToDictionary(ticket => ticket.GetProperty("id").GetGuid(),
                ticket => ticket.GetProperty("status").GetString()!);
        Assert.Equal("READY_FOR_PICKUP", statuses[id]);
        Assert.Equal("READY_FOR_PICKUP", statuses[readyAndCancelledId]);
        Assert.Equal("READY_FOR_PICKUP", statuses[completedAndReadyId]);
    }

    [Fact]
    public async Task Aggregate_status_rules_cover_cancelled_completed_checking_and_in_progress()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        await AddTicketAsync(app, CustomerId, CreatedAt,
            new List<ItemSeed> { new ItemSeed("CANCELLED-1", RepairTicketItemStatus.CANCELLED, CreatedAt) });
        await AddTicketAsync(app, CustomerId, CreatedAt.AddMinutes(-1), new List<ItemSeed>
        {
            new ItemSeed("COMPLETED-1", RepairTicketItemStatus.COMPLETED, CreatedAt),
            new ItemSeed("CANCELLED-2", RepairTicketItemStatus.CANCELLED, CreatedAt)
        });
        await AddTicketAsync(app, CustomerId, CreatedAt.AddMinutes(-2),
            new List<ItemSeed> { new ItemSeed("CHECKING-1", RepairTicketItemStatus.CHECKING, null) });
        await AddTicketAsync(app, CustomerId, CreatedAt.AddMinutes(-3),
            new List<ItemSeed> { new ItemSeed("IN-PROGRESS-1", RepairTicketItemStatus.IN_PROGRESS, null) });

        JsonElement all = await GetDataAsync(app, Management);
        Dictionary<string, string> statusesBySerial = all.GetProperty("items").EnumerateArray()
            .SelectMany(ticket => ticket.GetProperty("items").EnumerateArray().Select(item =>
                new KeyValuePair<string, string>(item.GetProperty("serialNumber").GetString()!,
                    ticket.GetProperty("status").GetString()!)))
            .ToDictionary(item => item.Key, item => item.Value);
        Assert.Equal("CANCELLED", statusesBySerial["CANCELLED-1"]);
        Assert.Equal("COMPLETED", statusesBySerial["COMPLETED-1"]);
        Assert.Equal("CHECKING", statusesBySerial["CHECKING-1"]);
        Assert.Equal("IN_PROGRESS", statusesBySerial["IN-PROGRESS-1"]);

        JsonElement cancelledFilter = await GetDataAsync(app, Management + "?status=CANCELLED");
        JsonElement completedFilter = await GetDataAsync(app, Management + "?status=COMPLETED");
        JsonElement checkingFilter = await GetDataAsync(app, Management + "?status=CHECKING");
        JsonElement progressFilter = await GetDataAsync(app, Management + "?status=IN_PROGRESS");
        Assert.Equal(1, cancelledFilter.GetProperty("totalCount").GetInt32());
        Assert.Equal(1, completedFilter.GetProperty("totalCount").GetInt32());
        Assert.Equal(1, checkingFilter.GetProperty("totalCount").GetInt32());
        Assert.Equal(1, progressFilter.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Customer_scope_uses_jwt_user_id_and_ignores_customer_and_contact_filters()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        await AddTicketAsync(app, CustomerId, CreatedAt,
            new List<ItemSeed> { new ItemSeed("OWN-SERIAL", RepairTicketItemStatus.CHECKING, null) });
        await AddTicketAsync(app, Guid.NewGuid(), CreatedAt,
            new List<ItemSeed> { new ItemSeed("OTHER-SERIAL", RepairTicketItemStatus.CHECKING, null) });

        JsonElement data = await GetDataAsync(app,
            Mine + $"?customerId={Guid.NewGuid()}&contactPhone=0000000000", "Customer", CustomerId);
        Assert.Equal(1, data.GetProperty("totalCount").GetInt32());
        Assert.Equal(CustomerId, data.GetProperty("items")[0].GetProperty("customerId").GetGuid());

        Guid mismatchedTicketId = await AddTicketAsync(app, Guid.NewGuid(), CreatedAt,
            new List<ItemSeed> { new ItemSeed("MISMATCHED-OWNER", RepairTicketItemStatus.CHECKING, null) });
        JsonElement afterMismatchedSeed = await GetDataAsync(app, Mine, "Customer", CustomerId);
        Assert.Equal(1, afterMismatchedSeed.GetProperty("totalCount").GetInt32());
        using HttpResponseMessage foreignDetail = await app.SendAsync(HttpMethod.Get,
            Mine + "/" + mismatchedTicketId, role: "Customer", actor: CustomerId);
        Assert.Equal(HttpStatusCode.NotFound, foreignDetail.StatusCode);
    }

    [Fact]
    public async Task Management_filters_customer_contact_and_created_date_before_count()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        Guid expected = await AddTicketAsync(app, CustomerId, CreatedAt,
            new List<ItemSeed> { new ItemSeed("FILTER-1", RepairTicketItemStatus.CHECKING, null) });
        await AddTicketAsync(app, CustomerId, CreatedAt.AddDays(-2),
            new List<ItemSeed> { new ItemSeed("FILTER-2", RepairTicketItemStatus.CHECKING, null) });
        await AddTicketAsync(app, Guid.NewGuid(), CreatedAt,
            new List<ItemSeed> { new ItemSeed("FILTER-3", RepairTicketItemStatus.CHECKING, null) });

        JsonElement data = await GetDataAsync(app, Management
            + $"?customerId={CustomerId}&contactPhone=090123&from={Uri.EscapeDataString(CreatedAt.ToString("O"))}"
            + $"&to={Uri.EscapeDataString(CreatedAt.ToString("O"))}&serialNumber=FILTER-1");
        Assert.Equal(1, data.GetProperty("totalCount").GetInt32());
        Assert.Equal(expected, data.GetProperty("items")[0].GetProperty("id").GetGuid());
    }

    [Theory]
    [InlineData("pageNumber=0")]
    [InlineData("pageSize=101")]
    [InlineData("status=UNKNOWN")]
    [InlineData("itemStatus=0")]
    [InlineData("from=2026-12-12&to=2026-12-10")]
    [InlineData("customerId=00000000-0000-0000-0000-000000000000")]
    [InlineData("serialNumber=bad%00serial")]
    public async Task Invalid_filters_are_rejected(string query)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Get, Management + "?" + query);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("Staff")]
    [InlineData("Business Admin")]
    [InlineData("Technical Admin")]
    public async Task Management_roles_can_read_repair_tickets(string role)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        await AddTicketAsync(app, CustomerId, CreatedAt,
            new List<ItemSeed> { new ItemSeed("ROLE-1", RepairTicketItemStatus.CHECKING, null) });
        JsonElement data = await GetDataAsync(app, Management, role);
        Assert.Equal(1, data.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Ticket_without_items_uses_checking_status()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        Guid ticketId = await AddTicketAsync(app, CustomerId, CreatedAt, new List<ItemSeed>());

        JsonElement data = await GetDataAsync(app, Management + "?status=CHECKING");
        Assert.Equal(1, data.GetProperty("totalCount").GetInt32());
        Assert.Equal(ticketId, data.GetProperty("items")[0].GetProperty("id").GetGuid());
        Assert.Equal(0, data.GetProperty("items")[0].GetProperty("itemCount").GetInt32());
    }

    [Fact]
    public async Task Detail_returns_full_header_and_item_fields_and_preserves_null_amount()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        Guid ticketId = await AddTicketAsync(app, CustomerId, CreatedAt,
            new List<ItemSeed> { new ItemSeed("DETAIL-1", RepairTicketItemStatus.CHECKING, null) });

        JsonElement data = await GetDataAsync(app, Mine + "/" + ticketId, "Customer", CustomerId);
        Assert.Equal(ticketId, data.GetProperty("id").GetGuid());
        Assert.Equal(CustomerId, data.GetProperty("customerId").GetGuid());
        Assert.Equal("Người nhận máy", data.GetProperty("contactName").GetString());
        Assert.Equal("CHECKING", data.GetProperty("status").GetString());
        JsonElement item = data.GetProperty("items")[0];
        Assert.Equal("DETAIL-1", item.GetProperty("serialNumber").GetString());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("totalAmount").ValueKind);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("customerApprovedAt").ValueKind);
    }

    [Fact]
    public async Task Customer_cannot_read_another_customers_ticket_and_management_requires_role()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        Guid ticketId = await AddTicketAsync(app, Guid.NewGuid(), CreatedAt,
            new List<ItemSeed> { new ItemSeed("PRIVATE-1", RepairTicketItemStatus.CHECKING, null) });
        using HttpResponseMessage foreign = await app.SendAsync(HttpMethod.Get, Mine + "/" + ticketId,
            role: "Customer", actor: CustomerId);
        using HttpResponseMessage missing = await app.SendAsync(HttpMethod.Get, Mine + "/" + Guid.NewGuid(),
            role: "Customer", actor: CustomerId);
        using HttpResponseMessage forbidden = await app.SendAsync(HttpMethod.Get, Management,
            role: "Customer", actor: CustomerId);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(await missing.Content.ReadAsStringAsync(), await foreign.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task Management_can_read_ticket_detail_and_missing_ticket_returns_not_found()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        Guid ticketId = await AddTicketAsync(app, CustomerId, CreatedAt,
            new List<ItemSeed> { new ItemSeed("MANAGEMENT-DETAIL", RepairTicketItemStatus.CHECKING, null) });

        JsonElement data = await GetDataAsync(app, Management + "/" + ticketId, "Business Admin");
        Assert.Equal(ticketId, data.GetProperty("id").GetGuid());
        Assert.Equal(CustomerId, data.GetProperty("customerId").GetGuid());

        using HttpResponseMessage missing = await app.SendAsync(HttpMethod.Get,
            Management + "/" + Guid.NewGuid(), role: "Staff");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }
}

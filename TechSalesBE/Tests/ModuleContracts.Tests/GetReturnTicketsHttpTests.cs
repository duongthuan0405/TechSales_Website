using System.Net;
using System.Text.Json;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Infrastructure.Persistence;
using AfterSaleModule.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class GetReturnTicketsHttpTests
{
    private const string Management = "/api/after-sale/returns/management";
    private const string Mine = "/api/after-sale/returns/my";
    private static readonly Guid Owner = Guid.Parse("11111111-0000-0000-0000-000000000001");
    private static readonly Guid OtherOwner = Guid.Parse("22222222-0000-0000-0000-000000000002");
    private static readonly Guid OrderId = Guid.Parse("33333333-0000-0000-0000-000000000003");

    private static async Task<List<Guid>> SeedAsync(AfterSaleLookupTestApp app)
    {
        List<Guid> ids = Enumerable.Range(1, 4).Select(index => Guid.Parse($"40000000-0000-0000-0000-{index:000000000000}")).ToList();
        await app.WithDatabaseAsync<AfterSaleDbContext>(async db =>
        {
            for (int index = 0; index < ids.Count; index++)
            {
                bool checking = index == 0 || index == 2;
                DateTimeOffset created = new DateTimeOffset(2026, 12, 10 + Math.Min(index, 2), 0, 0, 0, TimeSpan.Zero);
                Guid id = ids[index];
                db.ReturnTickets.Add(new ReturnTicketDbModel
                {
                    Id = id, OrderId = index < 2 ? OrderId : Guid.NewGuid(), CustomerId = index < 2 ? Owner : OtherOwner,
                    CreatedBy = Guid.NewGuid(), ContactName = "Người đại diện", ContactPhone = index == 0 ? "090111" : "090222",
                    ContactNote = "Không phải chủ hàng", ReasonDescription = "Hàng lỗi", CreatedAt = created, UpdatedAt = created,
                    Status = checking ? ReturnTicketStatus.CHECKING : ReturnTicketStatus.PROCESSING,
                    ReviewedAt = checking ? null : created, ReviewedBy = checking ? null : Guid.NewGuid(),
                    Items = new List<ReturnTicketItemDbModel>
                    {
                        new ReturnTicketItemDbModel
                        {
                            Id = Guid.NewGuid(), ReturnTicketId = id, ProductId = Guid.NewGuid(), SerialNumber = "A-" + index,
                            Decision = checking ? ReturnItemDecision.PENDING : ReturnItemDecision.ACCEPTED,
                            RefundAmount = checking ? null : 300, StockDisposition = checking ? null : ReturnStockDisposition.IN_STOCK,
                            CheckingDescription = checking ? null : "Nhận trả", InventoryProcessedAt = checking ? null : created
                        },
                        new ReturnTicketItemDbModel
                        {
                            Id = Guid.NewGuid(), ReturnTicketId = id, ProductId = Guid.NewGuid(), SerialNumber = "B-" + index,
                            Decision = checking ? ReturnItemDecision.PENDING : ReturnItemDecision.REJECTED,
                            RefundAmount = checking ? null : 0, CheckingDescription = checking ? null : "Không đủ điều kiện",
                            ReturnedToCustomerAt = checking ? null : created
                        }
                    }
                });
            }
            await db.SaveChangesAsync();
        });
        return ids;
    }

    private static async Task<JsonElement> GetDataAsync(AfterSaleLookupTestApp app, string path,
        string role = "Staff", Guid? actor = null)
    {
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Get, path, role: role, actor: actor);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("data").Clone();
    }

    [Theory]
    [InlineData("Staff")]
    [InlineData("Business Admin")]
    [InlineData("Technical Admin")]
    public async Task Management_can_read_all_tickets_with_stable_pagination_and_no_writes(string role)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        List<Guid> ids = await SeedAsync(app);
        app.WriteGuard.FailWrites = true;
        JsonElement first = await GetDataAsync(app, Management + "?pageNumber=1&pageSize=2", role);
        JsonElement second = await GetDataAsync(app, Management + "?pageNumber=2&pageSize=2", role);
        Assert.Equal(4, first.GetProperty("totalCount").GetInt32());
        Assert.Equal(ids[3], first.GetProperty("items")[0].GetProperty("id").GetGuid());
        Assert.Equal(ids[2], first.GetProperty("items")[1].GetProperty("id").GetGuid());
        Assert.Equal(ids[1], second.GetProperty("items")[0].GetProperty("id").GetGuid());
        Assert.Equal(ids[0], second.GetProperty("items")[1].GetProperty("id").GetGuid());
        Assert.Equal(2, first.GetProperty("items")[0].GetProperty("itemCount").GetInt32());
        Assert.Equal(300, first.GetProperty("items")[0].GetProperty("approvedRefundAmount").GetInt64());
        Assert.Equal(JsonValueKind.Null, second.GetProperty("items")[1].GetProperty("approvedRefundAmount").ValueKind);
    }

    [Fact]
    public async Task Filters_are_applied_before_count_and_paging_and_date_boundaries_are_inclusive()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        List<Guid> ids = await SeedAsync(app);
        JsonElement checking = await GetDataAsync(app, Management + "?status=checking&pageSize=1");
        Assert.Equal(2, checking.GetProperty("totalCount").GetInt32());
        Assert.Equal(ids[2], checking.GetProperty("items")[0].GetProperty("id").GetGuid());
        JsonElement customer = await GetDataAsync(app, Management + $"?customerId={Owner}&orderId={OrderId}&contactPhone=222");
        Assert.Equal(1, customer.GetProperty("totalCount").GetInt32());
        Assert.Equal(ids[1], customer.GetProperty("items")[0].GetProperty("id").GetGuid());
        string boundary = Uri.EscapeDataString("2026-12-11T07:00:00+07:00");
        JsonElement dates = await GetDataAsync(app, Management + $"?from={boundary}&to={boundary}");
        Assert.Equal(1, dates.GetProperty("totalCount").GetInt32());
        Assert.Equal(ids[1], dates.GetProperty("items")[0].GetProperty("id").GetGuid());
        JsonElement beyond = await GetDataAsync(app, Management + "?pageNumber=10&pageSize=2");
        Assert.Equal(4, beyond.GetProperty("totalCount").GetInt32());
        Assert.Equal(0, beyond.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task Customer_filter_and_contact_information_cannot_expand_my_scope()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        await SeedAsync(app);
        JsonElement mine = await GetDataAsync(app, Mine + $"?customerId={OtherOwner}&isManagement=true", "Customer", Owner);
        Assert.Equal(2, mine.GetProperty("totalCount").GetInt32());
        Assert.All(mine.GetProperty("items").EnumerateArray(), item => Assert.Equal(Owner, item.GetProperty("customerId").GetGuid()));
        JsonElement contact = await GetDataAsync(app, Mine + "?contactPhone=090222", "Customer", Owner);
        Assert.Equal(1, contact.GetProperty("totalCount").GetInt32());
        JsonElement stranger = await GetDataAsync(app, Mine + "?contactPhone=090222", "Customer", Guid.NewGuid());
        Assert.Equal(0, stranger.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Detail_loads_all_item_progress_and_preserves_null_vs_zero_and_approved_money_meaning()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        List<Guid> ids = await SeedAsync(app);
        JsonElement checking = await GetDataAsync(app, Mine + "/" + ids[0], "Customer", Owner);
        Assert.Equal(2, checking.GetProperty("items").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, checking.GetProperty("approvedRefundAmount").ValueKind);
        JsonElement reviewed = await GetDataAsync(app, Mine + "/" + ids[1], "Customer", Owner);
        Assert.Equal("PROCESSING", reviewed.GetProperty("status").GetString());
        Assert.Equal("Không phải chủ hàng", reviewed.GetProperty("contactNote").GetString());
        Assert.Equal(300, reviewed.GetProperty("approvedRefundAmount").GetInt64());
        Assert.True(reviewed.GetProperty("readyForRefund").GetBoolean());
        Assert.NotEqual(JsonValueKind.Null, reviewed.GetProperty("reviewedAt").ValueKind);
        JsonElement accepted = reviewed.GetProperty("items").EnumerateArray().Single(item => item.GetProperty("decision").GetString() == "ACCEPTED");
        JsonElement rejected = reviewed.GetProperty("items").EnumerateArray().Single(item => item.GetProperty("decision").GetString() == "REJECTED");
        Assert.Equal(300, accepted.GetProperty("refundAmount").GetInt64());
        Assert.NotEqual(JsonValueKind.Null, accepted.GetProperty("inventoryProcessedAt").ValueKind);
        Assert.Equal(0, rejected.GetProperty("refundAmount").GetInt64());
        Assert.NotEqual(JsonValueKind.Null, rejected.GetProperty("returnedToCustomerAt").ValueKind);
        Assert.False(reviewed.TryGetProperty("refundStatus", out _));
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Get, Mine + "/" + ids[1], role: "Customer", actor: Owner);
        Assert.True(response.Headers.CacheControl!.NoStore);
    }

    [Fact]
    public async Task Foreign_and_nonexistent_tickets_are_indistinguishable_to_a_customer()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        List<Guid> ids = await SeedAsync(app);
        using HttpResponseMessage foreign = await app.SendAsync(HttpMethod.Get, Mine + "/" + ids[2], role: "Customer", actor: Owner);
        using HttpResponseMessage missing = await app.SendAsync(HttpMethod.Get, Mine + "/" + Guid.NewGuid(), role: "Customer", actor: Owner);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(await foreign.Content.ReadAsStringAsync(), await missing.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Customer", HttpStatusCode.Forbidden)]
    public async Task Management_endpoints_restrict_access(string? role, HttpStatusCode expected)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        using HttpResponseMessage list = await app.SendAsync(HttpMethod.Get, Management, role: role);
        using HttpResponseMessage detail = await app.SendAsync(HttpMethod.Get, Management + "/" + Guid.NewGuid(), role: role);
        Assert.Equal(expected, list.StatusCode);
        Assert.Equal(expected, detail.StatusCode);
    }

    [Theory]
    [InlineData("pageNumber=0")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    [InlineData("pageNumber=2147483647&pageSize=100")]
    [InlineData("status=0")]
    [InlineData("status=UNKNOWN")]
    [InlineData("orderId=00000000-0000-0000-0000-000000000000")]
    [InlineData("customerId=00000000-0000-0000-0000-000000000000")]
    [InlineData("from=2026-12-12&to=2026-12-10")]
    [InlineData("contactPhone=bad%00value")]
    public async Task Invalid_query_filters_are_rejected(string query)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Get, Management + "?" + query);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Empty_ticket_id_and_actor_are_rejected_and_my_api_requires_login()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        using HttpResponseMessage empty = await app.SendAsync(HttpMethod.Get, Mine + "/" + Guid.Empty, role: "Customer", actor: Owner);
        using HttpResponseMessage actor = await app.SendAsync(HttpMethod.Get, Mine, role: "Customer", actor: Guid.Empty);
        using HttpResponseMessage anonymous = await app.SendAsync(HttpMethod.Get, Mine, role: null);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, actor.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }
}

using System.Net;
using System.Text.Json;
using AfterSaleModule.Contracts;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Domain.ValueObjects;
using AfterSaleModule.Infrastructure.Persistence;
using AfterSaleModule.Infrastructure.Persistence.Models;
using AfterSaleModule.Infrastructure.Repositories;
using AfterSaleModule.Infrastructure.Services;
using CommonModule.Presentation.Middlewares;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OrderingModule.Domain.Enums;
using OrderingModule.Infrastructure.Services;
using PaymentRefundModule.Contracts;
using PaymentRefundModule.Domain.Enums;
using PaymentRefundModule.Infrastructure.Persistence;
using PaymentRefundModule.Infrastructure.Persistence.Models;
using PaymentRefundModule.Infrastructure.Services;
using ReportingModule.Application.Ports;
using ReportingModule.Domain.ValueObjects;
using TechSalesBE.WebAPI.Integration;
using Xunit;
using CommonRegistration = CommonModule.Presentation.ModuleRegistration.ModuleRegistration;
using ReportingRegistration = ReportingModule.Presentation.ModuleRegistration.ModuleRegistration;

namespace ModuleContracts.Tests;

public sealed class StaffWorkOverviewHttpTests
{
    private const string Route = "/api/reports/staff-work-overview";

    [Theory]
    [InlineData("Staff", HttpStatusCode.OK, 1)]
    [InlineData("Business Admin", HttpStatusCode.OK, 1)]
    [InlineData("Technical Admin", HttpStatusCode.OK, 1)]
    [InlineData("Customer", HttpStatusCode.Forbidden, 0)]
    [InlineData(null, HttpStatusCode.Unauthorized, 0)]
    public async Task Work_overview_has_its_own_role_access_and_returns_only_grouped_counts(
        string? role, HttpStatusCode expected, int expectedCalls)
    {
        Source source = new Source(new StaffWorkCounts(1, 2, 3, 4, 5, 6, 7, 8, 9, 10));
        JsonElement body = await GetAsync(source, role, expected);
        Assert.Equal(expectedCalls, source.Calls);
        if (expected != HttpStatusCode.OK)
        {
            return;
        }
        JsonElement data = body.GetProperty("data");
        Assert.Equal(5, data.EnumerateObject().Count());
        Assert.Equal(1, data.GetProperty("orders").GetProperty("pending").GetInt32());
        Assert.Equal(5, data.GetProperty("returns").GetProperty("processing").GetInt32());
        Assert.Equal(8, data.GetProperty("repairs").GetProperty("readyForPickup").GetInt32());
        Assert.Equal(9, data.GetProperty("payments").GetProperty("pending").GetInt32());
        Assert.Equal(10, data.GetProperty("refunds").GetProperty("pending").GetInt32());
        Assert.Equal(10, data.EnumerateObject().Sum(group => group.Value.EnumerateObject().Count()));
        foreach (JsonProperty group in data.EnumerateObject())
        {
            foreach (JsonProperty count in group.Value.EnumerateObject())
            {
                Assert.Equal(JsonValueKind.Number, count.Value.ValueKind);
            }
        }
    }

    [Fact]
    public async Task A_missing_source_is_not_presented_as_zero_work()
    {
        JsonElement body = await GetAsync(null, "Staff", HttpStatusCode.ServiceUnavailable);
        Assert.Equal("REPORTING_STAFF_WORK_SOURCE_UNAVAILABLE", body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Invalid_counts_fail_instead_of_being_clamped_to_zero()
    {
        Source source = new Source(new StaffWorkCounts(0, 0, 0, 0, 0, 0, 0, 0, -1, 0));
        JsonElement body = await GetAsync(source, "Staff", HttpStatusCode.InternalServerError);
        Assert.Equal("REPORTING_STAFF_WORK_INVALID_SOURCE_DATA", body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Real_queries_count_backlog_and_match_repair_list_statuses_without_returning_details()
    {
        await using OrderSqliteStore orders = await OrderSqliteStore.CreateAsync();
        await using SqliteConnection afterConnection = new SqliteConnection("Data Source=:memory:");
        await using SqliteConnection moneyConnection = new SqliteConnection("Data Source=:memory:");
        await afterConnection.OpenAsync();
        await moneyConnection.OpenAsync();
        await using AfterSaleDbContext after = new AfterSaleDbContext(new DbContextOptionsBuilder<AfterSaleDbContext>()
            .UseSqlite(afterConnection).ReplaceService<IModelCustomizer, AfterSaleSqliteModelCustomizer>().Options);
        await using PaymentRefundDbContext money = new PaymentRefundDbContext(new DbContextOptionsBuilder<PaymentRefundDbContext>()
            .UseSqlite(moneyConnection).ReplaceService<IModelCustomizer, AfterSaleDbModelTests.ReportingSqliteModelCustomizer>().Options);
        await after.Database.EnsureCreatedAsync();
        await money.Database.EnsureCreatedAsync();
        ReportingStaffWorkAdapter adapter = new ReportingStaffWorkAdapter(new OrderWorkCountsQuery(orders.Db),
            new AfterSaleWorkCountsQuery(after), new PaymentRefundWorkCountsQuery(money));
        StaffWorkCounts empty = await adapter.ReadAsync(default);
        Assert.Equal(new StaffWorkCounts(0, 0, 0, 0, 0, 0, 0, 0, 0, 0), empty);

        DateTimeOffset old = new DateTimeOffset(2010, 1, 1, 0, 0, 0, TimeSpan.Zero);
        foreach (OrderStatus status in Enum.GetValues<OrderStatus>())
        {
            await orders.AddOrderAsync(Guid.NewGuid(), status, old);
        }
        await orders.AddOrderAsync(Guid.NewGuid(), OrderStatus.PENDING, old);

        foreach (ReturnTicketStatus status in Enum.GetValues<ReturnTicketStatus>())
        {
            after.ReturnTickets.Add(new ReturnTicketDbModel
            {
                Id = Guid.NewGuid(), OrderId = Guid.NewGuid(), CustomerId = Guid.NewGuid(), CreatedBy = Guid.NewGuid(),
                ContactName = "Contact", ContactPhone = "0900000000", ReasonDescription = "Reason",
                Status = status, CreatedAt = old, UpdatedAt = old
            });
        }
        AddRepair(after, (RepairTicketItemStatus.CHECKING, false), (RepairTicketItemStatus.CHECKING, false));
        AddRepair(after); // An empty historical ticket is CHECKING under the existing domain/list rules.
        AddRepair(after, (RepairTicketItemStatus.CHECKING, false), (RepairTicketItemStatus.IN_PROGRESS, false));
        AddRepair(after, (RepairTicketItemStatus.READY_FOR_PICKUP, false), (RepairTicketItemStatus.IN_PROGRESS, false));
        AddRepair(after, (RepairTicketItemStatus.CANCELLED, false), (RepairTicketItemStatus.CHECKING, false));
        AddRepair(after, (RepairTicketItemStatus.READY_FOR_PICKUP, false), (RepairTicketItemStatus.COMPLETED, true));
        AddRepair(after, (RepairTicketItemStatus.CANCELLED, false));
        AddRepair(after, (RepairTicketItemStatus.CANCELLED, true));
        AddRepair(after, (RepairTicketItemStatus.COMPLETED, true), (RepairTicketItemStatus.CANCELLED, true));
        await after.SaveChangesAsync();

        Guid method = Guid.NewGuid();
        money.TransactionMethods.Add(new TransactionMethodDbModel { Id = method, Name = "Cash", Code = "CASH", Type = TransactionMethodType.CASH });
        foreach (TransactionStatus status in Enum.GetValues<TransactionStatus>())
        {
            money.Payments.Add(new PaymentDbModel { Id = Guid.NewGuid(), Type = PaymentType.ORDER, OrderId = Guid.NewGuid(),
                TransactionMethodId = method, Status = status, Amount = 900_000, CreatedAt = old, UpdatedAt = old });
            money.Refunds.Add(new RefundDbModel { Id = Guid.NewGuid(), Type = RefundType.ORDER_CANCELATION, OrderId = Guid.NewGuid(),
                Status = status, Amount = 800_000, CreatedAt = old, UpdatedAt = old });
        }
        money.Payments.Add(new PaymentDbModel { Id = Guid.NewGuid(), Type = PaymentType.REPAIR, RepairRequestId = Guid.NewGuid(),
            TransactionMethodId = method, Status = TransactionStatus.PENDING, Amount = 100_000, CreatedAt = old, UpdatedAt = old });
        money.Refunds.Add(new RefundDbModel { Id = Guid.NewGuid(), Type = RefundType.ORDER_RETURN, OrderId = Guid.NewGuid(), ReturnTicketId = Guid.NewGuid(),
            Status = TransactionStatus.PENDING, Amount = 200_000, CreatedAt = old, UpdatedAt = old });
        await money.SaveChangesAsync();
        after.ChangeTracker.Clear();
        money.ChangeTracker.Clear();

        StaffWorkCounts counts = await adapter.ReadAsync(default);
        Assert.Equal(new StaffWorkCounts(2, 1, 1, 1, 1, 2, 3, 2, 2, 2), counts);
        RepairTicketRepository repository = new RepairTicketRepository(after, null!);
        foreach ((RepairTicketStatus status, int expected) in new[]
        {
            (RepairTicketStatus.CHECKING, counts.CheckingRepairs),
            (RepairTicketStatus.IN_PROGRESS, counts.InProgressRepairs),
            (RepairTicketStatus.READY_FOR_PICKUP, counts.ReadyForPickupRepairs)
        })
        {
            var page = await repository.GetPageAsync(new RepairTicketReadFilter(null, status, null, null, null, null, null, 1, 1), default);
            Assert.Equal(expected, page.TotalCount);
        }
        JsonElement data = (await GetAsync(adapter, "Staff", HttpStatusCode.OK)).GetProperty("data");
        Assert.Equal(2, data.GetProperty("orders").GetProperty("pending").GetInt32());
        Assert.Equal(2, data.GetProperty("repairs").GetProperty("readyForPickup").GetInt32());
        Assert.DoesNotContain("amount", data.GetRawText(), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("serial", data.GetRawText(), StringComparison.OrdinalIgnoreCase);
        Assert.Empty(after.ChangeTracker.Entries());
        Assert.Empty(money.ChangeTracker.Entries());
    }

    [Fact]
    public async Task A_provider_failure_never_returns_partial_success()
    {
        ReportingStaffWorkAdapter adapter = new ReportingStaffWorkAdapter(new ConstantOrders(), new FailedAfterSale(), new ConstantMoney());
        JsonElement body = await GetAsync(adapter, "Staff", HttpStatusCode.InternalServerError);
        Assert.False(body.GetProperty("success").GetBoolean());
    }

    private static void AddRepair(AfterSaleDbContext db, params (RepairTicketItemStatus Status, bool Delivered)[] devices)
    {
        RepairTicketDbModel ticket = AfterSaleDbModelTests.NewRepairTicket(Guid.NewGuid());
        foreach (var device in devices)
        {
            RepairTicketItemDbModel item = AfterSaleDbModelTests.NewRepairItem(ticket.Id, Guid.NewGuid().ToString(), 0);
            item.Status = device.Status;
            item.DeliveredToCustomerAt = device.Delivered ? DateTimeOffset.UtcNow : null;
            ticket.Items.Add(item);
        }
        db.RepairTickets.Add(ticket);
    }

    private static async Task<JsonElement> GetAsync(IStaffWorkSource? source, string? role, HttpStatusCode expected)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        CommonRegistration.RegisterModule(builder.Services, builder.Configuration);
        ReportingRegistration.RegisterModule(builder.Services, builder.Configuration);
        if (source != null)
        {
            builder.Services.AddSingleton(source);
        }
        builder.Services.AddAuthentication("StaffWorkTest")
            .AddScheme<AuthenticationSchemeOptions, OrderingTestAuthenticationHandler>("StaffWorkTest", _ => { });
        builder.Services.AddAuthorization();
        await using WebApplication app = builder.Build();
        app.UseMiddleware<GlobalExceptionMiddleware>();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        using HttpClient client = app.GetTestClient();
        using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, Route);
        if (role != null)
        {
            request.Headers.Add("X-Test-Actor", Guid.NewGuid().ToString());
            request.Headers.Add("X-Test-Role", role);
        }
        using HttpResponseMessage response = await client.SendAsync(request);
        string body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"Expected {expected}, got {response.StatusCode}: {body}");
        using JsonDocument document = JsonDocument.Parse(string.IsNullOrEmpty(body) ? "{}" : body);
        return document.RootElement.Clone();
    }

    private sealed class Source(StaffWorkCounts counts) : IStaffWorkSource
    {
        public int Calls { get; private set; }
        public Task<StaffWorkCounts> ReadAsync(CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(counts);
        }
    }
    private sealed class ConstantOrders : OrderingModule.Contracts.IOrderWorkCounts
    {
        public Task<OrderingModule.Contracts.OrderWorkCounts> GetAsync(CancellationToken cancellationToken) => Task.FromResult(new OrderingModule.Contracts.OrderWorkCounts(1, 2, 3));
    }
    private sealed class ConstantMoney : IPaymentRefundWorkCounts
    {
        public Task<PaymentRefundWorkCounts> GetAsync(CancellationToken cancellationToken) => Task.FromResult(new PaymentRefundWorkCounts(1, 2));
    }
    private sealed class FailedAfterSale : IAfterSaleWorkCounts
    {
        public Task<AfterSaleWorkCounts> GetAsync(CancellationToken cancellationToken) => Task.FromException<AfterSaleWorkCounts>(new InvalidOperationException("Provider unavailable"));
    }
}

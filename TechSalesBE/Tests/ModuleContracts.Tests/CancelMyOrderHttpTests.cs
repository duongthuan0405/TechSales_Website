using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderingModule.Application.Ports;
using OrderingModule.Domain.Enums;
using OrderingModule.Infrastructure.Persistence.Models;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class CancelMyOrderHttpTests
{
    [Theory]
    [InlineData("Customer", true, "PENDING", 200)]
    [InlineData("Customer", true, "APPROVED", 422)]
    [InlineData("Customer", true, "SHIPPING", 422)]
    [InlineData("Customer", true, "DELIVERED", 422)]
    [InlineData("Customer", false, "PENDING", 403)]
    [InlineData("Customer", false, "CANCELLED", 403)]
    [InlineData("Staff", true, "PENDING", 403)]
    [InlineData(null, true, "PENDING", 401)]
    public async Task Only_customer_owner_can_cancel_a_pending_order(string? role, bool owned, string status, int expected)
    {
        Reconciliation money = new Reconciliation();
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync(services => { ManualApprovalHttpTests.UseSqliteLifecycle(services); services.AddSingleton<IOrderingCancellationPayments>(money); });
        Guid customer = Guid.NewGuid();
        Guid order = await Seed(app, owned ? customer : Guid.NewGuid(), Enum.Parse<OrderStatus>(status));
        using HttpResponseMessage response = await app.SendAsync(HttpMethod.Post, $"/api/orders/my/{order}/cancel", role == null ? null : customer, role: role);
        Assert.Equal(expected, (int)response.StatusCode);
        Assert.Equal(expected == 200 ? OrderStatus.CANCELLED : Enum.Parse<OrderStatus>(status),
            await app.WithDatabaseAsync(db => db.Orders.Where(row => row.Id == order).Select(row => row.Status).SingleAsync()));
        Assert.Equal(expected == 200 ? 1 : 0, app.Mocks.ReleaseCalls);
        Assert.Equal(expected == 200 ? 1 : 0, app.Mocks.VoucherRestoreCalls);
        Assert.Equal(expected == 200 ? 1 : 0, money.Calls);
    }

    [Fact]
    public async Task Retry_does_not_release_stock_or_restore_voucher_twice_and_retries_financial_reconciliation()
    {
        Reconciliation money = new Reconciliation { Fail = true };
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync(services => { ManualApprovalHttpTests.UseSqliteLifecycle(services); services.AddSingleton<IOrderingCancellationPayments>(money); });
        Guid customer = Guid.NewGuid();
        Guid order = await Seed(app, customer, OrderStatus.PENDING);
        using HttpResponseMessage first = await app.SendAsync(HttpMethod.Post, $"/api/orders/my/{order}/cancel", customer, role: "Customer");
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        money.Fail = false;
        using HttpResponseMessage retry = await app.SendAsync(HttpMethod.Post, $"/api/orders/my/{order}/cancel", customer, role: "Customer");
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Equal(1, app.Mocks.ReleaseCalls);
        Assert.Equal(1, app.Mocks.VoucherRestoreCalls);
        Assert.Equal(2, money.Calls);
    }

    [Fact]
    public async Task Missing_order_returns_not_found_and_inventory_failure_keeps_order_pending()
    {
        await using OrderingHttpTestApp app = await OrderingHttpTestApp.CreateAsync(ManualApprovalHttpTests.UseSqliteLifecycle);
        Guid customer = Guid.NewGuid();
        using HttpResponseMessage missing = await app.SendAsync(HttpMethod.Post, $"/api/orders/my/{Guid.NewGuid()}/cancel", customer, role: "Customer");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Guid order = await Seed(app, customer, OrderStatus.PENDING);
        app.Mocks.FailInventoryRelease = true;
        using HttpResponseMessage failed = await app.SendAsync(HttpMethod.Post, $"/api/orders/my/{order}/cancel", customer, role: "Customer");
        Assert.Equal(HttpStatusCode.Conflict, failed.StatusCode);
        Assert.Equal(OrderStatus.PENDING, await app.WithDatabaseAsync(db => db.Orders.Where(row => row.Id == order).Select(row => row.Status).SingleAsync()));
    }

    private static Task<Guid> Seed(OrderingHttpTestApp app, Guid customer, OrderStatus status)
    {
        return app.WithDatabaseAsync(async db =>
        {
            Guid id = Guid.NewGuid();
            db.Orders.Add(new OrderDbModel { Id = id, UserId = customer, Status = status, TotalProductAmount = 100_000,
                TotalAmount = 100_000, ShippingAddressSnapshot = "Address", CreatedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
            return id;
        });
    }

    private sealed class Reconciliation : IOrderingCancellationPayments
    {
        public int Calls { get; private set; }
        public bool Fail { get; set; }
        public Task ReconcileAsync(Guid orderId, CancellationToken cancellationToken)
        {
            Calls++;
            return Fail ? Task.FromException(new InvalidOperationException("Payment provider unavailable")) : Task.CompletedTask;
        }
    }
}

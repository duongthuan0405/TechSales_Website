using CommonModule.BusinessExceptions;
using Microsoft.EntityFrameworkCore;
using PaymentRefundModule.Application.Ports;
using PaymentRefundModule.Application.Services;
using PaymentRefundModule.Domain.Enums;
using PaymentRefundModule.Infrastructure.Persistence.Models;
using Xunit;

namespace PaymentRefundModule.Tests;

public sealed class ReturnRefundTests
{
    [Fact]
    public async Task Ready_return_creates_pending_refund_and_retries_return_same_record()
    {
        await using var fixture = await CreateFixture();
        Guid ticket = fixture.ReturnSource!.TicketId;
        ReturnRefundCreationResult first = await fixture.ReturnCreation().EnsureAsync(ticket);
        ReturnRefundCreationResult second = await fixture.ReturnCreation().EnsureAsync(ticket);
        Assert.True(first.Created);
        Assert.False(second.Created);
        Assert.Equal(first.RefundId, second.RefundId);
        RefundDbModel row = Assert.Single(await fixture.Db.Refunds.ToListAsync());
        Assert.Equal(RefundType.ORDER_RETURN, row.Type);
        Assert.Equal(ticket, row.ReturnTicketId);
        Assert.Equal(fixture.OrderId, row.OrderId);
        Assert.Equal(300000, row.Amount);
        Assert.Equal(TransactionStatus.PENDING, row.Status);
        Assert.Null(row.CompletedAt);
    }

    [Theory]
    [InlineData("CHECKING", 300000, false)]
    [InlineData("CANCELLED", 300000, true)]
    [InlineData("PROCESSING", 300000, false)]
    [InlineData("PROCESSING", -1, true)]
    public async Task Invalid_or_unready_return_does_not_create_refund(string status, long amount, bool ready)
    {
        await using var fixture = await CreateFixture();
        fixture.ReturnSource = fixture.ReturnSource! with { Status = status, ApprovedAmount = amount, ReadyForRefund = ready };
        await Assert.ThrowsAsync<BusinessException>(() => fixture.ReturnCreation().EnsureAsync(fixture.ReturnSource.TicketId));
        Assert.Empty(await fixture.Db.Refunds.ToListAsync());
    }

    [Fact]
    public async Task Missing_or_unpriced_source_does_not_create_refund()
    {
        await using var fixture = await CreateFixture();
        await Assert.ThrowsAsync<BusinessException>(() => fixture.ReturnCreation().EnsureAsync(Guid.NewGuid()));
        fixture.ReturnSource = fixture.ReturnSource! with { ApprovedAmount = null };
        await Assert.ThrowsAsync<BusinessException>(() => fixture.ReturnCreation().EnsureAsync(fixture.ReturnSource.TicketId));
        Assert.Empty(await fixture.Db.Refunds.ToListAsync());
    }

    [Fact]
    public async Task Zero_approved_amount_does_not_create_financial_transaction()
    {
        await using var fixture = await CreateFixture();
        fixture.ReturnSource = fixture.ReturnSource! with { ApprovedAmount = 0 };
        var result = await fixture.ReturnCreation().EnsureAsync(fixture.ReturnSource.TicketId);
        Assert.Null(result.RefundId);
        Assert.Equal(0, result.Amount);
        Assert.Empty(await fixture.Db.Refunds.ToListAsync());
    }

    [Fact]
    public async Task Other_pending_and_successful_refunds_reduce_capacity_for_return()
    {
        await using var fixture = await CreateFixture();
        fixture.AddRefund(100000, TransactionStatus.SUCCESS);
        fixture.AddRefund(150000, TransactionStatus.PENDING);
        await fixture.Db.SaveChangesAsync();
        // 500000 collected - 250000 reserved < 300000 approved: never silently create only 250000.
        await Assert.ThrowsAsync<BusinessException>(() => fixture.ReturnCreation().EnsureAsync(fixture.ReturnSource!.TicketId));
        Assert.Equal(2, await fixture.Db.Refunds.CountAsync());
    }

    [Fact]
    public async Task Changed_approved_amount_does_not_create_another_refund()
    {
        await using var fixture = await CreateFixture();
        await fixture.ReturnCreation().EnsureAsync(fixture.ReturnSource!.TicketId);
        fixture.ReturnSource = fixture.ReturnSource with { ApprovedAmount = 200000 };
        await Assert.ThrowsAsync<BusinessException>(() => fixture.ReturnCreation().EnsureAsync(fixture.ReturnSource.TicketId));
        Assert.Single(await fixture.Db.Refunds.ToListAsync());
    }

    [Fact]
    public async Task Return_refund_can_be_manually_confirmed_once_with_receipt_and_actor()
    {
        await using var fixture = await CreateFixture();
        var created = await fixture.ReturnCreation().EnsureAsync(fixture.ReturnSource!.TicketId);
        Guid actor = Guid.NewGuid();
        var first = await fixture.Management().ConfirmAsync(created.RefundId!.Value, actor, "RETURN-RECEIPT-1", default);
        var second = await fixture.Management().ConfirmAsync(created.RefundId.Value, Guid.NewGuid(), "RETURN-RECEIPT-1", default);
        Assert.Equal("SUCCESS", first.Status);
        Assert.True(first.ConfirmedNow);
        Assert.False(second.ConfirmedNow);
        Assert.Equal(actor, second.ConfirmedBy);
        Assert.Equal(first.CompletedAt, second.CompletedAt);
        Assert.Equal("ORDER_RETURN", first.Type);
        await Assert.ThrowsAsync<BusinessException>(() => fixture.Management().ConfirmAsync(created.RefundId.Value, actor, "OTHER", default));
        var retry = await fixture.ReturnCreation().EnsureAsync(fixture.ReturnSource.TicketId);
        Assert.False(retry.Created);
        Assert.Equal("SUCCESS", retry.Status);
    }

    [Fact]
    public async Task Changed_source_blocks_manual_confirmation()
    {
        await using var fixture = await CreateFixture();
        var created = await fixture.ReturnCreation().EnsureAsync(fixture.ReturnSource!.TicketId);
        fixture.ReturnSource = fixture.ReturnSource with { ReadyForRefund = false };
        await Assert.ThrowsAsync<BusinessException>(() => fixture.Management().ConfirmAsync(created.RefundId!.Value, Guid.NewGuid(), "R1", default));
        Assert.Equal(TransactionStatus.PENDING, (await fixture.Db.Refunds.SingleAsync()).Status);
    }

    [Fact]
    public async Task Pending_payment_is_not_refundable()
    {
        await using var fixture = await CancellationRefundTests.Fixture.Create();
        fixture.ReturnSource = new ReturnRefundSource(Guid.NewGuid(), fixture.OrderId, "PROCESSING", 300000, true);
        await fixture.AddPayment(TransactionStatus.PENDING, TransactionMethodType.CASH, 500000);
        await Assert.ThrowsAsync<BusinessException>(() => fixture.ReturnCreation().EnsureAsync(fixture.ReturnSource.TicketId));
        Assert.Empty(await fixture.Db.Refunds.ToListAsync());
    }

    private static async Task<CancellationRefundTests.Fixture> CreateFixture()
    {
        var fixture = await CancellationRefundTests.Fixture.Create();
        fixture.ReturnSource = new ReturnRefundSource(Guid.NewGuid(), fixture.OrderId, "PROCESSING", 300000, true);
        await fixture.AddPayment(TransactionStatus.SUCCESS, TransactionMethodType.ONLINE, 500000);
        return fixture;
    }
}

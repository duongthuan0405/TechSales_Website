using AfterSaleModule.Contracts;
using PaymentRefundModule.Domain.Enums;
using OrderingModule.Contracts;
using TechSalesBE.WebAPI.Integration;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class ManagedPaymentReferenceSourceAdapterTests
{
    [Fact]
    public async Task Reads_actual_owner_and_amount_from_trusted_order_contract()
    {
        Source source = new Source();
        var adapter = new ManagedPaymentReferenceSourceAdapter(source, source);
        var result = await adapter.GetAsync(PaymentType.ORDER, source.OrderId);
        Assert.NotNull(result);
        Assert.Equal(source.CustomerId, result.CustomerId);
        Assert.Equal(source.OrderId, result.RefId);
        Assert.Equal(350000, result.Amount);
        Assert.True(result.IsCancelled);
    }

    [Fact]
    public async Task Missing_order_is_not_replaced_with_default_customer_or_amount()
    {
        Source source = new Source();
        var adapter = new ManagedPaymentReferenceSourceAdapter(source, source);
        Assert.Null(await adapter.GetAsync(PaymentType.ORDER, Guid.NewGuid()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Repair_uses_its_own_provider_even_when_id_matches_order(bool unpriced)
    {
        Source source = new Source();
        if (unpriced)
        {
            source.RepairAmount = null;
        }
        var adapter = new ManagedPaymentReferenceSourceAdapter(source, source);
        var result = await adapter.GetAsync(PaymentType.REPAIR, source.OrderId);
        Assert.NotNull(result);
        Assert.Equal(source.RepairOwner, result.CustomerId);
        Assert.Equal(source.RepairAmount, result.Amount);
        Assert.False(result.IsCancelled);
        Assert.Null(await adapter.GetAsync(PaymentType.REPAIR, Guid.NewGuid()));
    }

    private sealed class Source : IOrderManagementPaymentQuery, IRepairPaymentQuery
    {
        public Guid OrderId { get; } = Guid.NewGuid();
        public Guid CustomerId { get; } = Guid.NewGuid();
        public Guid RepairOwner { get; } = Guid.NewGuid();
        public long? RepairAmount { get; set; } = 160000;
        Task<RepairPaymentSnapshot?> IRepairPaymentQuery.GetAsync(Guid repairId, CancellationToken cancellationToken)
        {
            RepairPaymentSnapshot? result = null;
            if (repairId == OrderId)
            {
                result = new RepairPaymentSnapshot(RepairOwner, RepairAmount);
            }
            return Task.FromResult(result);
        }
        public Task<ManagedOrderPaymentSnapshot?> GetAsync(Guid orderId, CancellationToken cancellationToken = default)
        {
            ManagedOrderPaymentSnapshot? result = null;
            if (orderId == OrderId)
            {
                result = new ManagedOrderPaymentSnapshot(OrderId, CustomerId, 350000, true);
            }
            return Task.FromResult(result);
        }
    }
}

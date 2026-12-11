using AfterSaleModule.Contracts;
using OrderingModule.Contracts;
using PaymentRefundModule.Application.Ports;
using PaymentRefundModule.Domain.Enums;
using TechSalesBE.WebAPI.Integration;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class PaymentReferenceAdapterTests
{
    [Theory]
    [InlineData("missing")]
    [InlineData("foreign")]
    [InlineData("cancelled")]
    [InlineData("pending")]
    public async Task OrderUsesOwnershipContractAndPreservesCancelledState(string scenario)
    {
        Orders orders = new Orders(scenario);
        PaymentReferenceAdapter adapter = new PaymentReferenceAdapter(orders, new Repairs(null));
        PaymentReferenceSnapshot? result = await adapter.GetAsync(PaymentType.ORDER, orders.Id, orders.CustomerId);
        if (scenario == "missing")
        {
            Assert.Null(result);
        }
        else
        {
            Assert.NotNull(result);
            Assert.Equal(scenario != "foreign", result.IsOwned);
            Assert.Equal(scenario == "cancelled", result.IsCancelled);
            Assert.Equal(scenario == "foreign" ? (long?)null : 125000, result.Amount);
        }
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("foreign")]
    [InlineData("no-result")]
    [InlineData("ready")]
    public async Task RepairReadsProviderAndNeverExposesForeignBillAmount(string scenario)
    {
        Guid customer = Guid.NewGuid();
        RepairPaymentSnapshot? repair = scenario == "missing" ? null : new RepairPaymentSnapshot(
            scenario == "foreign" ? Guid.NewGuid() : customer, scenario == "no-result" ? null : 50000);
        PaymentReferenceAdapter adapter = new PaymentReferenceAdapter(new Orders("missing"), new Repairs(repair));
        PaymentReferenceSnapshot? result = await adapter.GetAsync(PaymentType.REPAIR, Guid.NewGuid(), customer);
        if (scenario == "missing")
        {
            Assert.Null(result);
        }
        else
        {
            Assert.NotNull(result);
            Assert.Equal(scenario != "foreign", result.IsOwned);
            Assert.Equal(scenario == "ready" ? 50000 : (long?)null, result.Amount);
        }
    }

    private sealed class Orders : IOrderPaymentQuery
    {
        private readonly string _scenario;
        public Guid Id { get; } = Guid.NewGuid();
        public Guid CustomerId { get; } = Guid.NewGuid();

        public Orders(string scenario)
        {
            _scenario = scenario;
        }

        public Task<OrderPaymentQueryResult> CheckAsync(Guid orderId, Guid customerId, CancellationToken cancellationToken = default)
        {
            Assert.Equal(Id, orderId);
            Assert.Equal(CustomerId, customerId);
            OrderPaymentQueryStatus status = _scenario switch
            {
                "missing" => OrderPaymentQueryStatus.NotFound,
                "foreign" => OrderPaymentQueryStatus.NotOwned,
                _ => OrderPaymentQueryStatus.Found
            };
            OrderPaymentSnapshot? order = status == OrderPaymentQueryStatus.Found
                ? new OrderPaymentSnapshot(Id, CustomerId, 125000,
                    _scenario == "cancelled" ? OrderPaymentState.Cancelled : OrderPaymentState.Pending) : null;
            return Task.FromResult(new OrderPaymentQueryResult(status, order));
        }

        public Task<long?> GetAmountAsync(Guid orderId, CancellationToken cancellationToken = default)
        {
            throw new InvalidOperationException("Amount-only queries must not bypass ownership validation.");
        }
    }

    private sealed class Repairs : IRepairPaymentQuery
    {
        private readonly RepairPaymentSnapshot? _result;

        public Repairs(RepairPaymentSnapshot? result)
        {
            _result = result;
        }

        public Task<RepairPaymentSnapshot?> GetAsync(Guid repairId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(_result);
        }
    }
}

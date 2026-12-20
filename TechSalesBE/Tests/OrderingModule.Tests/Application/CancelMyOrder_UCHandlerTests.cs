using CommonModule.BusinessExceptions;
using CommonModule.Domain.Exceptions;
using OrderingModule.Application.Exceptions;
using OrderingModule.Application.Ports;
using OrderingModule.Application.Repositories;
using OrderingModule.Application.Services;
using OrderingModule.Application.UseCases.CancelMyOrder;
using OrderingModule.Domain.Entities;
using OrderingModule.Domain.Enums;
using OrderingModule.Domain.Exceptions;
using Xunit;

namespace OrderingModule.Tests.Application;

public sealed class CancelMyOrder_UCHandlerTests
{
    private static readonly DateTimeOffset FixedUpdatedAt =
        new DateTimeOffset(2026, 12, 5, 14, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Handle_throws_not_found_when_order_does_not_exist()
    {
        TestContext context = CreateContext();
        context.Repository.Order = null;

        BusinessException exception = await Assert.ThrowsAsync<BusinessException>(
            () => context.Handler.Handle(context.Input, CancellationToken.None));

        Assert.Equal(BusinessExceptionCode.NOT_FOUND, exception.Code);
        Assert.Equal(BusinessExceptionMessage.OrderNotFound, exception.Message);
        AssertNoSideEffects(context);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_cancels_pending_order_and_invokes_restore_even_when_adapter_has_no_voucher(bool hasVoucher)
    {
        TestContext context = CreateContext(hasVoucherUsage: hasVoucher);

        CancelMyOrder_UCOutput output = await context.Handler.Handle(context.Input, CancellationToken.None);

        Assert.Equal(context.OrderId, output.OrderId);
        Assert.Equal(nameof(OrderStatus.CANCELLED), output.Status);
        Assert.True(output.Changed);
        Assert.Equal(OrderStatus.CANCELLED, context.Repository.PersistedOrderStatus);
        Assert.Equal(FixedUpdatedAt, context.Repository.PersistedUpdatedAt);
        Assert.Equal(1, context.Inventory.ReleaseCallCount);
        Assert.Equal(1, context.Promotions.RestoreUsageCallCount);
        Assert.Equal(hasVoucher ? 1 : 0, context.Promotions.RestoredVoucherUsageCount);
        Assert.Equal(1, context.Repository.UpdateCallCount);
    }

    [Fact]
    public async Task Handle_rejects_order_owned_by_another_customer()
    {
        TestContext context = CreateContext(actorId: Guid.NewGuid());

        BusinessException exception = await Assert.ThrowsAsync<BusinessException>(
            () => context.Handler.Handle(context.Input, CancellationToken.None));

        Assert.Equal(BusinessExceptionCode.FORBIDDEN, exception.Code);
        Assert.Equal(BusinessExceptionMessage.OrderCancellationNotOwned, exception.Message);
        AssertNoSideEffects(context);
    }

    [Fact]
    public async Task Handle_returns_success_for_cancelled_order_owned_by_actor_without_repeating_side_effects()
    {
        TestContext context = CreateContext(OrderStatus.CANCELLED);

        CancelMyOrder_UCOutput output = await context.Handler.Handle(context.Input, CancellationToken.None);

        Assert.Equal(nameof(OrderStatus.CANCELLED), output.Status);
        Assert.False(output.Changed);
        AssertNoSideEffects(context);
        Assert.Equal(0, context.Repository.UpdateCallCount);
    }

    [Fact]
    public async Task Handle_rejects_cancelled_order_when_actor_is_not_owner()
    {
        TestContext context = CreateContext(OrderStatus.CANCELLED, actorId: Guid.NewGuid());

        BusinessException exception = await Assert.ThrowsAsync<BusinessException>(
            () => context.Handler.Handle(context.Input, CancellationToken.None));

        Assert.Equal(BusinessExceptionCode.FORBIDDEN, exception.Code);
        Assert.Equal(0, context.Inventory.ReleaseCallCount);
        Assert.Equal(0, context.Promotions.RestoreUsageCallCount);
        Assert.Equal(0, context.Repository.UpdateCallCount);
    }

    [Theory]
    [InlineData((int)OrderStatus.APPROVED)]
    [InlineData((int)OrderStatus.SHIPPING)]
    [InlineData((int)OrderStatus.DELIVERED)]
    public async Task Handle_rejects_non_pending_order(int status)
    {
        TestContext context = CreateContext((OrderStatus)status);

        DomainException exception = await Assert.ThrowsAsync<DomainException>(
            () => context.Handler.Handle(context.Input, CancellationToken.None));

        Assert.Equal(DomainExceptionCode.INVALID_ORDER_STATUS_TRANSITION, exception.Code);
        Assert.Equal(DomainExceptionMessage.CustomerCancellationNotAllowed, exception.Message);
        AssertNoSideEffects(context);
    }

    [Fact]
    public async Task Handle_propagates_inventory_failure_without_calling_promotion_or_updating_order()
    {
        TestContext context = CreateContext();
        context.Inventory.ThrowOnRelease = true;

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => context.Handler.Handle(context.Input, CancellationToken.None));

        Assert.Equal(1, context.Inventory.ReleaseCallCount);
        Assert.Equal(0, context.Promotions.RestoreUsageCallCount);
        Assert.Equal(0, context.Repository.UpdateCallCount);
        Assert.Equal(OrderStatus.PENDING, context.Repository.PersistedOrderStatus);
    }

    [Fact]
    public async Task Handle_propagates_promotion_failure_without_updating_order()
    {
        TestContext context = CreateContext();
        context.Promotions.ThrowOnRestore = true;

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => context.Handler.Handle(context.Input, CancellationToken.None));

        Assert.Equal(1, context.Inventory.ReleaseCallCount);
        Assert.Equal(1, context.Promotions.RestoreUsageCallCount);
        Assert.Equal(0, context.Repository.UpdateCallCount);
        Assert.Equal(OrderStatus.PENDING, context.Repository.PersistedOrderStatus);
    }

    [Fact]
    public async Task Handle_propagates_persistence_failure_and_rolls_back_local_fake_state()
    {
        TestContext context = CreateContext();
        context.Repository.ThrowOnUpdate = true;

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => context.Handler.Handle(context.Input, CancellationToken.None));

        Assert.Equal(OrderStatus.PENDING, context.Repository.PersistedOrderStatus);
        Assert.Null(context.Repository.PersistedUpdatedAt);
        Assert.Empty(context.Repository.PendingChanges);
        Assert.Equal(1, context.Inventory.ReleaseCallCount);
        Assert.Equal(1, context.Promotions.RestoreUsageCallCount);
    }

    [Fact]
    public async Task Handle_serializes_concurrent_requests_and_executes_side_effects_once()
    {
        TestContext context = CreateContext();

        Task<CancelMyOrder_UCOutput> first = context.Handler.Handle(context.Input, CancellationToken.None);
        Task<CancelMyOrder_UCOutput> second = context.Handler.Handle(context.Input, CancellationToken.None);
        CancelMyOrder_UCOutput[] outputs = await Task.WhenAll(first, second);

        Assert.All(outputs, output => Assert.Equal(nameof(OrderStatus.CANCELLED), output.Status));
        Assert.Equal(1, context.Inventory.ReleaseCallCount);
        Assert.Equal(1, context.Promotions.RestoreUsageCallCount);
        Assert.Equal(1, context.Repository.UpdateCallCount);
    }

    [Fact]
    public async Task Committed_cancellation_survives_payment_error_and_retry_reconciles_again()
    {
        CancellationPayments payments = new CancellationPayments { ThrowOnCall = true };
        TestContext context = CreateContext(cancellationPayments: payments);
        await context.Handler.Handle(context.Input, CancellationToken.None);
        Assert.Equal(OrderStatus.CANCELLED, context.Repository.PersistedOrderStatus);
        Assert.Equal(1, payments.Calls);
        await context.Handler.Handle(context.Input, CancellationToken.None);
        Assert.Equal(2, payments.Calls);
        Assert.Equal(1, context.Inventory.ReleaseCallCount);
    }

    private static TestContext CreateContext(
        OrderStatus status = OrderStatus.PENDING,
        Guid? actorId = null,
        bool hasVoucherUsage = false,
        IOrderingCancellationPayments? cancellationPayments = null)
    {
        Guid orderId = Guid.NewGuid();
        Guid customerId = Guid.NewGuid();
        Guid currentActorId = actorId ?? customerId;
        Order order = new Order(
            orderId,
            customerId,
            status,
            10_000,
            0,
            0,
            10_000,
            "Địa chỉ giao hàng",
            FixedUpdatedAt.AddDays(-1),
            status == OrderStatus.CANCELLED ? FixedUpdatedAt.AddDays(-1) : null,
            new List<OrderItem>
            {
                new OrderItem(orderId, Guid.NewGuid(), 10_000, 1)
            });
        FakeOrderRepository repository = new FakeOrderRepository(order);
        FakeOrderingInventory inventory = new FakeOrderingInventory();
        FakeOrderingPromotions promotions = new FakeOrderingPromotions(hasVoucherUsage);
        FakeExecuteAtomically executeAtomically = new FakeExecuteAtomically(repository);
        FixedTimeProvider timeProvider = new FixedTimeProvider(FixedUpdatedAt);
        CancelMyOrder_UCHandler handler = new CancelMyOrder_UCHandler(
            repository,
            executeAtomically,
            inventory,
            promotions,
            timeProvider, cancellationPayments ?? new CancellationPayments(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<CancelMyOrder_UCHandler>.Instance);
        CancelMyOrder_UCInput input = new CancelMyOrder_UCInput(currentActorId, orderId);

        return new TestContext(orderId, input, repository, inventory, promotions, handler);
    }

    private static void AssertNoSideEffects(TestContext context)
    {
        Assert.Equal(0, context.Inventory.ReleaseCallCount);
        Assert.Equal(0, context.Promotions.RestoreUsageCallCount);
    }

    private sealed class TestContext
    {
        public Guid OrderId { get; }
        public CancelMyOrder_UCInput Input { get; }
        public FakeOrderRepository Repository { get; }
        public FakeOrderingInventory Inventory { get; }
        public FakeOrderingPromotions Promotions { get; }
        public CancelMyOrder_UCHandler Handler { get; }

        public TestContext(Guid orderId, CancelMyOrder_UCInput input, FakeOrderRepository repository,
            FakeOrderingInventory inventory, FakeOrderingPromotions promotions, CancelMyOrder_UCHandler handler)
        {
            OrderId = orderId;
            Input = input;
            Repository = repository;
            Inventory = inventory;
            Promotions = promotions;
            Handler = handler;
        }
    }

    private sealed class FakeOrderRepository : IOrderRepository
    {
        public Order? Order { get; set; }
        public OrderStatus? PersistedOrderStatus { get; private set; }
        public DateTimeOffset? PersistedUpdatedAt { get; private set; }
        public int UpdateCallCount { get; private set; }
        public bool ThrowOnUpdate { get; set; }
        public List<OrderStatus> PendingChanges { get; } = new List<OrderStatus>();
        private DateTimeOffset? PendingUpdatedAt { get; set; }

        public FakeOrderRepository(Order order)
        {
            Order = order;
            PersistedOrderStatus = order.Status;
            PersistedUpdatedAt = order.UpdatedAt;
        }

        public Task<Order?> GetByIdAsync(Guid orderId, CancellationToken cancellationToken) =>
            Task.FromResult(Order != null && Order.Id == orderId ? Order : null);

        public Task<Order?> GetByIdForUpdateAsync(Guid orderId, CancellationToken cancellationToken) =>
            GetByIdAsync(orderId, cancellationToken);

        public Task<List<OrderItem>> GetItemsByOrderIdAsync(Guid orderId, CancellationToken cancellationToken) =>
            Task.FromResult(Order?.Items ?? new List<OrderItem>());

        public Task<OrderPage> GetPageAsync(OrderQueryFilter filter, CancellationToken cancellationToken) =>
            Task.FromResult(new OrderPage(new List<Order>(), 0));

        public Task AddAsync(Order order, CancellationToken cancellationToken)
        {
            Order = order;
            return Task.CompletedTask;
        }

        public Task AddOrderItemUnitsAsync(List<OrderItemUnit> units, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task UpdateAsync(Order order, CancellationToken cancellationToken)
        {
            UpdateCallCount++;
            if (ThrowOnUpdate)
            {
                throw new InvalidOperationException("Simulated order persistence failure.");
            }

            PendingChanges.Add(order.Status);
            PendingUpdatedAt = order.UpdatedAt;
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public void CommitPendingChanges()
        {
            if (PendingChanges.Count > 0)
            {
                PersistedOrderStatus = PendingChanges[^1];
                PersistedUpdatedAt = PendingUpdatedAt;
            }

            RollbackPendingChanges();
        }

        public void RollbackPendingChanges()
        {
            PendingChanges.Clear();
            PendingUpdatedAt = null;
        }
    }

    private sealed class FakeExecuteAtomically : IExecuteAtomically
    {
        private readonly FakeOrderRepository _repository;
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);

        public FakeExecuteAtomically(FakeOrderRepository repository)
        {
            _repository = repository;
        }

        public async Task<T> ExecuteAtomicallyAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken)
        {
            await _gate.WaitAsync(cancellationToken);
            try
            {
                T result = await action();
                _repository.CommitPendingChanges();
                return result;
            }
            catch
            {
                _repository.RollbackPendingChanges();
                throw;
            }
            finally
            {
                _gate.Release();
            }
        }
    }

    private sealed class FakeOrderingInventory : IOrderingInventory
    {
        public int ReleaseCallCount { get; private set; }
        public bool ThrowOnRelease { get; set; }

        public Task ReserveAsync(Guid orderId, List<OrderingInventoryItem> items, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task AssignUnitsAsync(Guid orderId, List<OrderingProductSerial> units, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task ReleaseAsync(Guid orderId, CancellationToken cancellationToken)
        {
            ReleaseCallCount++;
            if (ThrowOnRelease)
            {
                throw new InvalidOperationException("Simulated Inventory release failure.");
            }

            return Task.CompletedTask;
        }

        public Task MarkUnitsSoldAsync(Guid orderId, List<OrderingProductSerial> units, CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }

    private sealed class FakeOrderingPromotions : IOrderingPromotions
    {
        private readonly bool _hasVoucherUsage;

        public int RestoreUsageCallCount { get; private set; }
        public int RestoredVoucherUsageCount { get; private set; }
        public bool ThrowOnRestore { get; set; }

        public FakeOrderingPromotions(bool hasVoucherUsage)
        {
            _hasVoucherUsage = hasVoucherUsage;
        }

        public Task<OrderingVoucher?> GetVoucherAsync(string code, CancellationToken cancellationToken) =>
            Task.FromResult<OrderingVoucher?>(null);

        public Task UseAsync(Guid voucherId, Guid orderId, Guid customerId, long productAmount, long discountAmount,
            CancellationToken cancellationToken) => Task.CompletedTask;

        public Task RestoreUsageAsync(Guid orderId, CancellationToken cancellationToken)
        {
            RestoreUsageCallCount++;
            if (ThrowOnRestore)
            {
                throw new InvalidOperationException("Simulated Promotion restore failure.");
            }

            if (_hasVoucherUsage)
            {
                RestoredVoucherUsageCount++;
            }

            return Task.CompletedTask;
        }
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _now;

        public FixedTimeProvider(DateTimeOffset now)
        {
            _now = now;
        }

        public override DateTimeOffset GetUtcNow() => _now;
    }
    private sealed class CancellationPayments : IOrderingCancellationPayments
    {
        public int Calls { get; private set; }
        public bool ThrowOnCall { get; init; }
        public Task ReconcileAsync(Guid orderId, CancellationToken cancellationToken)
        {
            Calls++;
            if (ThrowOnCall)
            {
                throw new HttpRequestException("Payment provider unavailable");
            }
            return Task.CompletedTask;
        }
    }
}

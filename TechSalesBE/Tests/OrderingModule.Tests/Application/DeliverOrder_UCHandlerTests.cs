using CommonModule.BusinessExceptions;
using CommonModule.Domain.Exceptions;
using OrderingModule.Application.Exceptions;
using OrderingModule.Application.Repositories;
using OrderingModule.Application.Services;
using OrderingModule.Application.UseCases.DeliverOrder;
using OrderingModule.Domain.Entities;
using OrderingModule.Domain.Enums;
using OrderingModule.Domain.Exceptions;
using Xunit;

namespace OrderingModule.Tests.Application;

public sealed class DeliverOrder_UCHandlerTests
{
    private static readonly DateTimeOffset FixedUpdatedAt =
        new DateTimeOffset(2026, 12, 5, 13, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Handle_throws_not_found_when_order_does_not_exist()
    {
        TestContext context = CreateContext();
        context.Repository.Order = null;

        BusinessException exception = await Assert.ThrowsAsync<BusinessException>(
            () => context.Handler.Handle(new DeliverOrder_UCInput(context.OrderId), CancellationToken.None));

        Assert.Equal(BusinessExceptionCode.NOT_FOUND, exception.Code);
        Assert.Equal(BusinessExceptionMessage.OrderNotFound, exception.Message);
        Assert.Equal(0, context.Repository.UpdateCallCount);
    }

    [Fact]
    public async Task Handle_transitions_shipping_order_to_delivered_and_updates_timestamp()
    {
        TestContext context = CreateContext(OrderStatus.SHIPPING);

        DeliverOrder_UCOutput output = await context.Handler.Handle(
            new DeliverOrder_UCInput(context.OrderId),
            CancellationToken.None);

        Assert.Equal(context.OrderId, output.OrderId);
        Assert.Equal(nameof(OrderStatus.DELIVERED), output.Status);
        Assert.True(output.Changed);
        Assert.Equal(OrderStatus.DELIVERED, context.Repository.PersistedOrderStatus);
        Assert.Equal(FixedUpdatedAt, context.Repository.PersistedUpdatedAt);
        Assert.Equal(FixedUpdatedAt, context.Repository.Order!.UpdatedAt);
        Assert.Equal(1, context.Repository.UpdateCallCount);
    }

    [Fact]
    public async Task Handle_returns_success_for_delivered_order_without_updating_again()
    {
        TestContext context = CreateContext(OrderStatus.DELIVERED);
        DateTimeOffset deliveredAt = context.Repository.Order!.UpdatedAt!.Value;

        DeliverOrder_UCOutput output = await context.Handler.Handle(
            new DeliverOrder_UCInput(context.OrderId),
            CancellationToken.None);

        Assert.Equal(nameof(OrderStatus.DELIVERED), output.Status);
        Assert.False(output.Changed);
        Assert.Equal(0, context.Repository.UpdateCallCount);
        Assert.Equal(deliveredAt, context.Repository.PersistedUpdatedAt);
    }

    [Theory]
    [InlineData((int)OrderStatus.PENDING)]
    [InlineData((int)OrderStatus.APPROVED)]
    [InlineData((int)OrderStatus.CANCELLED)]
    public async Task Handle_rejects_order_status_that_cannot_transition_to_delivered(int status)
    {
        TestContext context = CreateContext((OrderStatus)status);

        DomainException exception = await Assert.ThrowsAsync<DomainException>(
            () => context.Handler.Handle(new DeliverOrder_UCInput(context.OrderId), CancellationToken.None));

        Assert.Equal(DomainExceptionCode.INVALID_ORDER_STATUS_TRANSITION, exception.Code);
        Assert.Equal(DomainExceptionMessage.InvalidOrderStatusTransition, exception.Message);
        Assert.Equal(0, context.Repository.UpdateCallCount);
    }

    [Fact]
    public async Task Handle_propagates_persistence_failure_and_rolls_back_fake_transaction_state()
    {
        TestContext context = CreateContext(OrderStatus.SHIPPING);
        context.Repository.ThrowOnUpdate = true;

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => context.Handler.Handle(new DeliverOrder_UCInput(context.OrderId), CancellationToken.None));

        Assert.Equal(OrderStatus.SHIPPING, context.Repository.PersistedOrderStatus);
        Assert.Null(context.Repository.PersistedUpdatedAt);
        Assert.Empty(context.Repository.PendingChanges);
    }

    [Fact]
    public async Task Handle_serializes_concurrent_requests_and_updates_once()
    {
        TestContext context = CreateContext(OrderStatus.SHIPPING);

        Task<DeliverOrder_UCOutput> first = context.Handler.Handle(
            new DeliverOrder_UCInput(context.OrderId), CancellationToken.None);
        Task<DeliverOrder_UCOutput> second = context.Handler.Handle(
            new DeliverOrder_UCInput(context.OrderId), CancellationToken.None);
        DeliverOrder_UCOutput[] outputs = await Task.WhenAll(first, second);

        Assert.All(outputs, output => Assert.Equal(nameof(OrderStatus.DELIVERED), output.Status));
        Assert.Equal(1, context.Repository.UpdateCallCount);
        Assert.Equal(OrderStatus.DELIVERED, context.Repository.PersistedOrderStatus);
    }

    private static TestContext CreateContext(OrderStatus status = OrderStatus.SHIPPING)
    {
        Guid orderId = Guid.NewGuid();
        Order order = new Order(
            orderId,
            Guid.NewGuid(),
            status,
            10_000,
            0,
            0,
            10_000,
            "Địa chỉ giao hàng",
            FixedUpdatedAt.AddDays(-1),
            status == OrderStatus.DELIVERED ? FixedUpdatedAt.AddDays(-1) : null,
            new List<OrderItem>
            {
                new OrderItem(orderId, Guid.NewGuid(), 10_000, 1)
            });
        FakeOrderRepository repository = new FakeOrderRepository(order);
        FakeExecuteAtomically executeAtomically = new FakeExecuteAtomically(repository);
        FixedTimeProvider timeProvider = new FixedTimeProvider(FixedUpdatedAt);
        DeliverOrder_UCHandler handler = new DeliverOrder_UCHandler(repository, executeAtomically, timeProvider);

        return new TestContext(orderId, repository, handler);
    }

    private sealed class TestContext
    {
        public Guid OrderId { get; }
        public FakeOrderRepository Repository { get; }
        public DeliverOrder_UCHandler Handler { get; }

        public TestContext(Guid orderId, FakeOrderRepository repository, DeliverOrder_UCHandler handler)
        {
            OrderId = orderId;
            Repository = repository;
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

    private sealed class FixedTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _now;

        public FixedTimeProvider(DateTimeOffset now)
        {
            _now = now;
        }

        public override DateTimeOffset GetUtcNow() => _now;
    }
}

using CommonModule.BusinessExceptions;
using CommonModule.Domain.Exceptions;
using OrderingModule.Application.Exceptions;
using OrderingModule.Application.Ports;
using OrderingModule.Application.Repositories;
using OrderingModule.Application.Services;
using OrderingModule.Application.UseCases.ShipOrder;
using OrderingModule.Domain.Entities;
using OrderingModule.Domain.Enums;
using OrderingModule.Domain.Exceptions;
using Xunit;

namespace OrderingModule.Tests.Application;

public sealed class ShipOrder_UCHandlerTests
{
    private static readonly DateTimeOffset FixedUpdatedAt =
        new DateTimeOffset(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Handle_throws_not_found_when_order_does_not_exist()
    {
        TestContext context = CreateContext();
        context.Repository.Order = null;

        BusinessException exception = await Assert.ThrowsAsync<BusinessException>(
            () => context.Handler.Handle(new ShipOrder_UCInput(context.OrderId), CancellationToken.None));

        Assert.Equal(BusinessExceptionCode.NOT_FOUND, exception.Code);
        Assert.Equal(BusinessExceptionMessage.OrderNotFound, exception.Message);
        Assert.Equal(0, context.Inventory.MarkUnitsSoldCallCount);
    }

    [Fact]
    public async Task Handle_transitions_approved_order_to_shipping_and_marks_assigned_units_sold()
    {
        TestContext context = CreateContext(OrderStatus.APPROVED, new[] { 2, 1 });

        ShipOrder_UCOutput output = await context.Handler.Handle(
            new ShipOrder_UCInput(context.OrderId),
            CancellationToken.None);

        Assert.Equal(context.OrderId, output.OrderId);
        Assert.Equal(nameof(OrderStatus.SHIPPING), output.Status);
        Assert.True(output.Changed);
        Assert.Equal(OrderStatus.SHIPPING, context.Repository.PersistedOrderStatus);
        Assert.Equal(FixedUpdatedAt, context.Repository.PersistedUpdatedAt);
        Assert.Equal(1, context.Inventory.MarkUnitsSoldCallCount);
        Assert.Collection(
            context.Inventory.MarkedUnits,
            unit => Assert.Equal(new OrderingProductSerial(context.ProductIds[0], "SERIAL-1-1"), unit),
            unit => Assert.Equal(new OrderingProductSerial(context.ProductIds[0], "SERIAL-1-2"), unit),
            unit => Assert.Equal(new OrderingProductSerial(context.ProductIds[1], "SERIAL-2-1"), unit));
        Assert.Equal(0, context.Inventory.ReserveCallCount);
        Assert.Equal(0, context.Inventory.ReleaseCallCount);
    }

    [Fact]
    public async Task Handle_returns_success_for_shipping_order_without_repeating_inventory_side_effect()
    {
        TestContext context = CreateContext(OrderStatus.SHIPPING);

        ShipOrder_UCOutput output = await context.Handler.Handle(
            new ShipOrder_UCInput(context.OrderId),
            CancellationToken.None);

        Assert.Equal(nameof(OrderStatus.SHIPPING), output.Status);
        Assert.False(output.Changed);
        Assert.Equal(0, context.Inventory.MarkUnitsSoldCallCount);
        Assert.Equal(0, context.Repository.UpdateCallCount);
    }

    [Theory]
    [InlineData((int)OrderStatus.PENDING)]
    [InlineData((int)OrderStatus.DELIVERED)]
    [InlineData((int)OrderStatus.CANCELLED)]
    public async Task Handle_rejects_order_status_that_cannot_transition_to_shipping(int status)
    {
        TestContext context = CreateContext((OrderStatus)status);

        DomainException exception = await Assert.ThrowsAsync<DomainException>(
            () => context.Handler.Handle(new ShipOrder_UCInput(context.OrderId), CancellationToken.None));

        Assert.Equal(DomainExceptionCode.INVALID_ORDER_STATUS_TRANSITION, exception.Code);
        Assert.Equal(0, context.Inventory.MarkUnitsSoldCallCount);
    }

    [Fact]
    public async Task Handle_rejects_order_with_missing_serials()
    {
        TestContext context = CreateContext(OrderStatus.APPROVED);
        context.Repository.Order!.Items[0].SerialNumbers.Clear();

        DomainException exception = await Assert.ThrowsAsync<DomainException>(
            () => context.Handler.Handle(new ShipOrder_UCInput(context.OrderId), CancellationToken.None));

        Assert.Equal(DomainExceptionCode.ORDER_ITEM_UNIT_COUNT_MISMATCH, exception.Code);
        Assert.Equal(0, context.Inventory.MarkUnitsSoldCallCount);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Handle_rejects_invalid_serials(string? serialNumber)
    {
        TestContext context = CreateContext(OrderStatus.APPROVED);
        context.Repository.Order!.Items[0].SerialNumbers[0] = serialNumber!;

        DomainException exception = await Assert.ThrowsAsync<DomainException>(
            () => context.Handler.Handle(new ShipOrder_UCInput(context.OrderId), CancellationToken.None));

        Assert.Equal(DomainExceptionCode.INVALID_ORDER_ITEM_UNIT, exception.Code);
        Assert.Equal(0, context.Inventory.MarkUnitsSoldCallCount);
    }

    [Fact]
    public async Task Handle_rejects_duplicate_serials()
    {
        TestContext context = CreateContext(OrderStatus.APPROVED, new[] { 2 });
        context.Repository.Order!.Items[0].SerialNumbers[1] = context.Repository.Order.Items[0].SerialNumbers[0];

        DomainException exception = await Assert.ThrowsAsync<DomainException>(
            () => context.Handler.Handle(new ShipOrder_UCInput(context.OrderId), CancellationToken.None));

        Assert.Equal(DomainExceptionCode.DUPLICATE_ORDER_ITEM_UNIT_SERIAL, exception.Code);
        Assert.Equal(0, context.Inventory.MarkUnitsSoldCallCount);
    }

    [Fact]
    public async Task Handle_propagates_inventory_failure_without_persisting_shipping_status()
    {
        TestContext context = CreateContext(OrderStatus.APPROVED);
        context.Inventory.ThrowOnMarkUnitsSold = true;

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => context.Handler.Handle(new ShipOrder_UCInput(context.OrderId), CancellationToken.None));

        Assert.Equal(OrderStatus.APPROVED, context.Repository.PersistedOrderStatus);
        Assert.Equal(0, context.Repository.UpdateCallCount);
        Assert.Equal(1, context.Inventory.MarkUnitsSoldCallCount);
    }

    [Fact]
    public async Task Handle_rolls_back_local_staged_changes_when_order_persistence_fails()
    {
        TestContext context = CreateContext(OrderStatus.APPROVED);
        context.Repository.ThrowOnUpdate = true;

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => context.Handler.Handle(new ShipOrder_UCInput(context.OrderId), CancellationToken.None));

        Assert.Equal(OrderStatus.APPROVED, context.Repository.PersistedOrderStatus);
        Assert.Null(context.Repository.PersistedUpdatedAt);
        Assert.Equal(1, context.Inventory.MarkUnitsSoldCallCount);
        Assert.Empty(context.Repository.PendingChanges);
    }

    [Fact]
    public async Task Handle_does_not_repeat_inventory_side_effect_for_concurrent_requests()
    {
        TestContext context = CreateContext(OrderStatus.APPROVED);

        Task<ShipOrder_UCOutput> first = context.Handler.Handle(
            new ShipOrder_UCInput(context.OrderId), CancellationToken.None);
        Task<ShipOrder_UCOutput> second = context.Handler.Handle(
            new ShipOrder_UCInput(context.OrderId), CancellationToken.None);
        ShipOrder_UCOutput[] outputs = await Task.WhenAll(first, second);

        Assert.All(outputs, output => Assert.Equal(nameof(OrderStatus.SHIPPING), output.Status));
        Assert.Equal(1, context.Inventory.MarkUnitsSoldCallCount);
        Assert.Equal(1, context.Repository.UpdateCallCount);
    }

    private static TestContext CreateContext(OrderStatus status = OrderStatus.APPROVED, int[]? quantities = null)
    {
        int[] itemQuantities = quantities ?? new[] { 1 };
        Guid orderId = Guid.NewGuid();
        List<Guid> productIds = new List<Guid>();
        List<OrderItem> items = new List<OrderItem>();
        long totalAmount = 0;

        for (int itemIndex = 0; itemIndex < itemQuantities.Length; itemIndex++)
        {
            Guid productId = Guid.NewGuid();
            productIds.Add(productId);
            List<string> serialNumbers = new List<string>();
            for (int serialIndex = 0; serialIndex < itemQuantities[itemIndex]; serialIndex++)
            {
                serialNumbers.Add($"SERIAL-{itemIndex + 1}-{serialIndex + 1}");
            }

            OrderItem item = new OrderItem(orderId, productId, 10_000, itemQuantities[itemIndex], serialNumbers);
            items.Add(item);
            totalAmount += item.Price * item.Quantity;
        }

        Order order = new Order(
            orderId,
            Guid.NewGuid(),
            status,
            totalAmount,
            0,
            0,
            totalAmount,
            "Địa chỉ giao hàng",
            FixedUpdatedAt.AddDays(-1),
            null,
            items);
        FakeOrderRepository repository = new FakeOrderRepository(order);
        FakeOrderingInventory inventory = new FakeOrderingInventory();
        FakeExecuteAtomically transaction = new FakeExecuteAtomically(repository);
        FixedTimeProvider timeProvider = new FixedTimeProvider(FixedUpdatedAt);
        ShipOrder_UCHandler handler = new ShipOrder_UCHandler(repository, transaction, inventory, timeProvider);

        return new TestContext(orderId, productIds, repository, inventory, handler);
    }

    private sealed class TestContext
    {
        public Guid OrderId { get; }
        public List<Guid> ProductIds { get; }
        public FakeOrderRepository Repository { get; }
        public FakeOrderingInventory Inventory { get; }
        public ShipOrder_UCHandler Handler { get; }

        public TestContext(Guid orderId, List<Guid> productIds, FakeOrderRepository repository,
            FakeOrderingInventory inventory, ShipOrder_UCHandler handler)
        {
            OrderId = orderId;
            ProductIds = productIds;
            Repository = repository;
            Inventory = inventory;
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

        private DateTimeOffset? PendingUpdatedAt { get; set; }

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
        public int MarkUnitsSoldCallCount { get; private set; }
        public int ReserveCallCount { get; private set; }
        public int ReleaseCallCount { get; private set; }
        public bool ThrowOnMarkUnitsSold { get; set; }
        public List<OrderingProductSerial> MarkedUnits { get; } = new List<OrderingProductSerial>();

        public Task ReserveAsync(Guid orderId, List<OrderingInventoryItem> items, CancellationToken cancellationToken)
        {
            ReserveCallCount++;
            return Task.CompletedTask;
        }

        public Task AssignUnitsAsync(Guid orderId, List<OrderingProductSerial> units, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task ReleaseAsync(Guid orderId, CancellationToken cancellationToken)
        {
            ReleaseCallCount++;
            return Task.CompletedTask;
        }

        public Task MarkUnitsSoldAsync(Guid orderId, List<OrderingProductSerial> units, CancellationToken cancellationToken)
        {
            MarkUnitsSoldCallCount++;
            if (ThrowOnMarkUnitsSold)
            {
                throw new InvalidOperationException("Simulated Inventory failure.");
            }

            MarkedUnits.AddRange(units);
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
}

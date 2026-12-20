using CommonModule.BusinessExceptions;
using CommonModule.Domain.Exceptions;
using OrderingModule.Application.Exceptions;
using OrderingModule.Application.Ports;
using OrderingModule.Application.Repositories;
using OrderingModule.Application.Services;
using OrderingModule.Application.UseCases.ApproveOrder;
using OrderingModule.Domain.Entities;
using OrderingModule.Domain.Enums;
using OrderingModule.Domain.Exceptions;
using Xunit;

namespace OrderingModule.Tests.Application;

public sealed class ApproveOrder_UCHandlerTests
{
    private static readonly DateTimeOffset FixedUpdatedAt =
        new DateTimeOffset(2026, 12, 5, 10, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task Handle_throws_not_found_when_order_does_not_exist()
    {
        TestContext context = CreateContext();
        context.Repository.Order = null;

        BusinessException exception = await Assert.ThrowsAsync<BusinessException>(
            () => context.Handler.Handle(new ApproveOrder_UCInput(context.OrderId, context.Inventory.ReservedUnits), CancellationToken.None));

        Assert.Equal(BusinessExceptionCode.NOT_FOUND, exception.Code);
        Assert.Equal(BusinessExceptionMessage.OrderNotFound, exception.Message);
        Assert.Equal(0, context.Payments.GetLatestOrderPaymentCallCount);
        Assert.Equal(0, context.Inventory.GetReservedUnitsCallCount);
        Assert.Equal(0, context.Repository.AddOrderItemUnitsCallCount);
    }

    [Fact]
    public async Task Handle_returns_success_for_already_approved_order_without_repeating_side_effects()
    {
        TestContext context = CreateContext(OrderStatus.APPROVED);

        ApproveOrder_UCOutput output = await context.Handler.Handle(
            new ApproveOrder_UCInput(context.OrderId, context.Inventory.ReservedUnits),
            CancellationToken.None);

        Assert.Equal(context.OrderId, output.OrderId);
        Assert.Equal(nameof(OrderStatus.APPROVED), output.Status);
        Assert.False(output.Changed);
        Assert.Equal(0, context.Payments.GetLatestOrderPaymentCallCount);
        Assert.Equal(0, context.Inventory.GetReservedUnitsCallCount);
        Assert.Equal(0, context.Repository.AddOrderItemUnitsCallCount);
        Assert.Equal(0, context.Repository.UpdateCallCount);
        Assert.Empty(context.Repository.PersistedUnits);
    }

    [Theory]
    [InlineData((int)OrderStatus.SHIPPING)]
    [InlineData((int)OrderStatus.DELIVERED)]
    [InlineData((int)OrderStatus.CANCELLED)]
    public async Task Handle_rejects_order_status_that_cannot_transition_to_approved(int status)
    {
        TestContext context = CreateContext((OrderStatus)status);

        DomainException exception = await Assert.ThrowsAsync<DomainException>(
            () => context.Handler.Handle(new ApproveOrder_UCInput(context.OrderId, context.Inventory.ReservedUnits), CancellationToken.None));

        Assert.Equal(DomainExceptionCode.INVALID_ORDER_STATUS_TRANSITION, exception.Code);
        Assert.Equal(DomainExceptionMessage.InvalidOrderStatusTransition, exception.Message);
        Assert.Equal(0, context.Payments.GetLatestOrderPaymentCallCount);
        Assert.Equal(0, context.Inventory.GetReservedUnitsCallCount);
        Assert.Equal(0, context.Repository.AddOrderItemUnitsCallCount);
    }

    [Fact]
    public async Task Handle_approves_online_order_when_payment_is_successful()
    {
        TestContext context = CreateContext(payment: new OrderingPaymentSnapshot("SUCCESS", "ONLINE", "SAMPLE"));

        ApproveOrder_UCOutput output = await context.Handler.Handle(
            new ApproveOrder_UCInput(context.OrderId, context.Inventory.ReservedUnits),
            CancellationToken.None);

        AssertSuccessfulApproval(context, output);
    }

    [Theory]
    [InlineData("PENDING")]
    [InlineData("FAILED")]
    [InlineData("CANCELLED")]
    public async Task Handle_rejects_online_payment_that_is_not_successful(string paymentStatus)
    {
        TestContext context = CreateContext(payment: new OrderingPaymentSnapshot(
            paymentStatus,
            "ONLINE",
            "SAMPLE"));

        await AssertPaymentRejected(context);
    }

    [Fact]
    public async Task Handle_rejects_online_payment_with_missing_status()
    {
        TestContext context = CreateContext(payment: new OrderingPaymentSnapshot(null, "ONLINE", "SAMPLE"));

        await AssertPaymentRejected(context);
    }

    [Fact]
    public async Task Handle_rejects_when_payment_does_not_exist()
    {
        TestContext context = CreateContext(paymentExists: false);

        await AssertPaymentRejected(context);
    }

    [Fact]
    public async Task Handle_rejects_payment_with_missing_transaction_method_type()
    {
        TestContext context = CreateContext(payment: new OrderingPaymentSnapshot("SUCCESS", null, "SAMPLE"));

        await AssertPaymentRejected(context);
    }

    [Fact]
    public async Task Handle_does_not_infer_cash_from_a_cod_code()
    {
        TestContext context = CreateContext(payment: new OrderingPaymentSnapshot("SUCCESS", null, "COD"));

        await AssertPaymentRejected(context);
    }

    [Fact]
    public async Task Handle_allows_cash_order_with_pending_payment()
    {
        TestContext context = CreateContext(payment: new OrderingPaymentSnapshot("PENDING", "CASH", "CASH_FIXTURE"));

        ApproveOrder_UCOutput output = await context.Handler.Handle(
            new ApproveOrder_UCInput(context.OrderId, context.Inventory.ReservedUnits),
            CancellationToken.None);

        AssertSuccessfulApproval(context, output);
    }

    [Fact]
    public async Task Handle_rejects_unknown_transaction_method_type()
    {
        TestContext context = CreateContext(payment: new OrderingPaymentSnapshot("SUCCESS", "UNKNOWN", "SAMPLE"));

        await AssertPaymentRejected(context);
    }

    [Fact]
    public async Task Handle_rejects_order_when_inventory_returns_too_few_serials()
    {
        TestContext context = CreateContext();
        context.Inventory.ReservedUnits.Clear();

        DomainException exception = await Assert.ThrowsAsync<DomainException>(
            () => context.Handler.Handle(new ApproveOrder_UCInput(context.OrderId, context.Inventory.ReservedUnits), CancellationToken.None));

        Assert.Equal(DomainExceptionCode.ORDER_ITEM_UNIT_COUNT_MISMATCH, exception.Code);
        AssertNoUnitsWereStaged(context);
    }

    [Fact]
    public async Task Handle_rejects_serials_when_total_count_matches_but_product_distribution_does_not()
    {
        TestContext context = CreateContext(quantities: new[] { 1, 1 });
        context.Inventory.ReservedUnits = new List<OrderingProductSerial>
        {
            new OrderingProductSerial(context.ProductIds[0], "SERIAL-PRODUCT-1-A"),
            new OrderingProductSerial(context.ProductIds[0], "SERIAL-PRODUCT-1-B")
        };

        DomainException exception = await Assert.ThrowsAsync<DomainException>(
            () => context.Handler.Handle(new ApproveOrder_UCInput(context.OrderId, context.Inventory.ReservedUnits), CancellationToken.None));

        Assert.Equal(DomainExceptionCode.ORDER_ITEM_UNIT_COUNT_MISMATCH, exception.Code);
        Assert.Equal(DomainExceptionMessage.OrderItemUnitCountMismatch, exception.Message);
        AssertNoUnitsWereStaged(context);
    }

    [Fact]
    public async Task Handle_rejects_serial_for_product_not_in_order()
    {
        TestContext context = CreateContext();
        context.Inventory.ReservedUnits = new List<OrderingProductSerial>
        {
            new OrderingProductSerial(Guid.NewGuid(), "SERIAL-1")
        };

        DomainException exception = await Assert.ThrowsAsync<DomainException>(
            () => context.Handler.Handle(new ApproveOrder_UCInput(context.OrderId, context.Inventory.ReservedUnits), CancellationToken.None));

        Assert.Equal(DomainExceptionCode.ORDER_ITEM_UNIT_PRODUCT_MISMATCH, exception.Code);
        AssertNoUnitsWereStaged(context);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Handle_rejects_empty_or_whitespace_serial(string serialNumber)
    {
        TestContext context = CreateContext();
        context.Inventory.ReservedUnits = new List<OrderingProductSerial>
        {
            new OrderingProductSerial(context.ProductIds[0], serialNumber)
        };

        DomainException exception = await Assert.ThrowsAsync<DomainException>(
            () => context.Handler.Handle(new ApproveOrder_UCInput(context.OrderId, context.Inventory.ReservedUnits), CancellationToken.None));

        Assert.Equal(DomainExceptionCode.INVALID_ORDER_ITEM_UNIT, exception.Code);
        AssertNoUnitsWereStaged(context);
    }

    [Fact]
    public async Task Handle_rejects_null_serial()
    {
        TestContext context = CreateContext();
        context.Inventory.ReservedUnits = new List<OrderingProductSerial>
        {
            new OrderingProductSerial(context.ProductIds[0], null!)
        };

        DomainException exception = await Assert.ThrowsAsync<DomainException>(
            () => context.Handler.Handle(new ApproveOrder_UCInput(context.OrderId, context.Inventory.ReservedUnits), CancellationToken.None));

        Assert.Equal(DomainExceptionCode.INVALID_ORDER_ITEM_UNIT, exception.Code);
        AssertNoUnitsWereStaged(context);
    }

    [Fact]
    public async Task Handle_rejects_duplicate_product_serial_pair()
    {
        TestContext context = CreateContext(quantities: new[] { 2 });
        context.Inventory.ReservedUnits = new List<OrderingProductSerial>
        {
            new OrderingProductSerial(context.ProductIds[0], "DUPLICATE"),
            new OrderingProductSerial(context.ProductIds[0], "DUPLICATE")
        };

        DomainException exception = await Assert.ThrowsAsync<DomainException>(
            () => context.Handler.Handle(new ApproveOrder_UCInput(context.OrderId, context.Inventory.ReservedUnits), CancellationToken.None));

        Assert.Equal(DomainExceptionCode.DUPLICATE_ORDER_ITEM_UNIT_SERIAL, exception.Code);
        AssertNoUnitsWereStaged(context);
    }

    [Fact]
    public async Task Handle_assigns_serials_to_matching_products_for_multiple_order_items()
    {
        TestContext context = CreateContext(quantities: new[] { 2, 1 });

        ApproveOrder_UCOutput output = await context.Handler.Handle(
            new ApproveOrder_UCInput(context.OrderId, context.Inventory.ReservedUnits),
            CancellationToken.None);

        AssertSuccessfulApproval(context, output);
        Assert.Equal(3, context.Repository.PersistedUnits.Count);
        Assert.Equal(2, context.Repository.PersistedUnits.Count(unit => unit.ProductId == context.ProductIds[0]));
        Assert.Equal(1, context.Repository.PersistedUnits.Count(unit => unit.ProductId == context.ProductIds[1]));
        Assert.All(context.Repository.PersistedUnits, unit =>
        {
            Assert.Equal(context.OrderId, unit.OrderId);
            Assert.Null(unit.Status);
        });
    }

    [Fact]
    public async Task Handle_does_not_reserve_inventory_or_mark_units_sold()
    {
        TestContext context = CreateContext();

        await context.Handler.Handle(new ApproveOrder_UCInput(context.OrderId, context.Inventory.ReservedUnits), CancellationToken.None);

        Assert.Equal(0, context.Inventory.ReserveCallCount);
        Assert.Equal(0, context.Inventory.MarkUnitsSoldCallCount);
        Assert.Equal(0, context.Inventory.ReleaseCallCount);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_rolls_back_staged_changes_when_persistence_fails(bool failAddingUnits)
    {
        TestContext context = CreateContext();
        context.Repository.ThrowOnAddUnits = failAddingUnits;
        context.Repository.ThrowOnUpdate = !failAddingUnits;

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => context.Handler.Handle(new ApproveOrder_UCInput(context.OrderId, context.Inventory.ReservedUnits), CancellationToken.None));

        Assert.Empty(context.Repository.PersistedUnits);
        Assert.Equal(OrderStatus.PENDING, context.Repository.PersistedOrderStatus);
        Assert.Null(context.Repository.PersistedUpdatedAt);
        Assert.Empty(context.Repository.PendingUnits);
    }

    [Fact]
    public async Task Handle_is_idempotent_for_two_concurrent_requests_with_a_serializing_transaction()
    {
        TestContext context = CreateContext();

        Task<ApproveOrder_UCOutput> firstRequest = context.Handler.Handle(
            new ApproveOrder_UCInput(context.OrderId, context.Inventory.ReservedUnits),
            CancellationToken.None);
        Task<ApproveOrder_UCOutput> secondRequest = context.Handler.Handle(
            new ApproveOrder_UCInput(context.OrderId, context.Inventory.ReservedUnits),
            CancellationToken.None);
        ApproveOrder_UCOutput[] outputs = await Task.WhenAll(firstRequest, secondRequest);

        Assert.All(outputs, output => Assert.Equal(nameof(OrderStatus.APPROVED), output.Status));
        Assert.Equal(1, context.Repository.AddOrderItemUnitsCallCount);
        Assert.Single(context.Repository.PersistedUnits);
        Assert.Equal(1, context.Payments.GetLatestOrderPaymentCallCount);
        Assert.Equal(1, context.Inventory.GetReservedUnitsCallCount);
    }

    private static TestContext CreateContext(
        OrderStatus status = OrderStatus.PENDING,
        OrderingPaymentSnapshot? payment = null,
        bool paymentExists = true,
        int[]? quantities = null)
    {
        int[] itemQuantities = quantities ?? new[] { 1 };
        Guid orderId = Guid.NewGuid();
        List<Guid> productIds = new List<Guid>();
        List<OrderItem> items = new List<OrderItem>();
        for (int index = 0; index < itemQuantities.Length; index++)
        {
            Guid productId = Guid.NewGuid();
            productIds.Add(productId);
            List<string>? serials = null;
            if (status == OrderStatus.APPROVED)
            {
                serials = Enumerable.Range(1, itemQuantities[index]).Select(number => $"SERIAL-{index + 1}-{number}").ToList();
            }
            items.Add(new OrderItem(orderId, productId, 10_000, itemQuantities[index], serials));
        }

        long totalAmount = 0;
        foreach (OrderItem item in items)
        {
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
        for (int itemIndex = 0; itemIndex < items.Count; itemIndex++)
        {
            for (int serialIndex = 0; serialIndex < items[itemIndex].Quantity; serialIndex++)
            {
                inventory.ReservedUnits.Add(new OrderingProductSerial(
                    items[itemIndex].ProductId,
                    $"SERIAL-{itemIndex + 1}-{serialIndex + 1}"));
            }
        }

        OrderingPaymentSnapshot? configuredPayment = payment;
        if (configuredPayment == null && paymentExists)
        {
            configuredPayment = new OrderingPaymentSnapshot("SUCCESS", "ONLINE", "SAMPLE_ONLINE_CODE");
        }

        FakeOrderingPayments payments = new FakeOrderingPayments(configuredPayment);
        FakeExecuteAtomically executeAtomically = new FakeExecuteAtomically(repository);
        FixedTimeProvider timeProvider = new FixedTimeProvider(FixedUpdatedAt);
        ApproveOrder_UCHandler handler = new ApproveOrder_UCHandler(
            repository,
            executeAtomically,
            inventory,
            payments,
            timeProvider);

        return new TestContext(orderId, productIds, repository, inventory, payments, handler);
    }

    private static void AssertSuccessfulApproval(TestContext context, ApproveOrder_UCOutput output)
    {
        Assert.Equal(context.OrderId, output.OrderId);
        Assert.Equal(nameof(OrderStatus.APPROVED), output.Status);
        Assert.Equal(OrderStatus.APPROVED, context.Repository.PersistedOrderStatus);
        Assert.Equal(FixedUpdatedAt, context.Repository.PersistedUpdatedAt);
        Assert.Equal(context.Repository.PersistedUnits.Count, context.Repository.AddedUnitCountOnLastCommit);
        Assert.Equal(1, context.Repository.UpdateCallCount);
        Assert.Equal(1, context.Inventory.GetReservedUnitsCallCount);
    }

    private static async Task AssertPaymentRejected(TestContext context)
    {
        BusinessException exception = await Assert.ThrowsAsync<BusinessException>(
            () => context.Handler.Handle(new ApproveOrder_UCInput(context.OrderId, context.Inventory.ReservedUnits), CancellationToken.None));

        Assert.Equal(BusinessExceptionCode.CONFLICT, exception.Code);
        Assert.Equal(BusinessExceptionMessage.OrderPaymentNotEligibleForApproval, exception.Message);
        Assert.Equal(0, context.Inventory.GetReservedUnitsCallCount);
        AssertNoUnitsWereStaged(context);
    }

    private static void AssertNoUnitsWereStaged(TestContext context)
    {
        Assert.Equal(0, context.Repository.AddOrderItemUnitsCallCount);
        Assert.Empty(context.Repository.PendingUnits);
        Assert.Empty(context.Repository.PersistedUnits);
        Assert.Equal(OrderStatus.PENDING, context.Repository.PersistedOrderStatus);
    }

    private sealed class TestContext
    {
        public Guid OrderId { get; }
        public List<Guid> ProductIds { get; }
        public FakeOrderRepository Repository { get; }
        public FakeOrderingInventory Inventory { get; }
        public FakeOrderingPayments Payments { get; }
        public ApproveOrder_UCHandler Handler { get; }

        public TestContext(
            Guid orderId,
            List<Guid> productIds,
            FakeOrderRepository repository,
            FakeOrderingInventory inventory,
            FakeOrderingPayments payments,
            ApproveOrder_UCHandler handler)
        {
            OrderId = orderId;
            ProductIds = productIds;
            Repository = repository;
            Inventory = inventory;
            Payments = payments;
            Handler = handler;
        }
    }

    private sealed class FakeOrderRepository : IOrderRepository
    {
        public Order? Order { get; set; }
        public List<OrderItemUnit> PendingUnits { get; } = new List<OrderItemUnit>();
        public List<OrderItemUnit> PersistedUnits { get; } = new List<OrderItemUnit>();
        public OrderStatus? PersistedOrderStatus { get; private set; }
        public DateTimeOffset? PersistedUpdatedAt { get; private set; }
        public int AddedUnitCountOnLastCommit { get; private set; }
        public int AddOrderItemUnitsCallCount { get; private set; }
        public int UpdateCallCount { get; private set; }
        public bool ThrowOnAddUnits { get; set; }
        public bool ThrowOnUpdate { get; set; }

        private OrderStatus? _pendingOrderStatus;
        private DateTimeOffset? _pendingUpdatedAt;

        public FakeOrderRepository(Order? order)
        {
            Order = order;
            PersistedOrderStatus = order?.Status;
            PersistedUpdatedAt = order?.UpdatedAt;
        }

        public Task<Order?> GetByIdAsync(Guid orderId, CancellationToken cancellationToken)
        {
            return Task.FromResult(Order != null && Order.Id == orderId ? Order : null);
        }

        public Task<Order?> GetByIdForUpdateAsync(Guid orderId, CancellationToken cancellationToken)
        {
            return GetByIdAsync(orderId, cancellationToken);
        }

        public Task<List<OrderItem>> GetItemsByOrderIdAsync(Guid orderId, CancellationToken cancellationToken)
        {
            return Task.FromResult(Order?.Items ?? new List<OrderItem>());
        }

        public Task<OrderPage> GetPageAsync(OrderQueryFilter filter, CancellationToken cancellationToken)
        {
            return Task.FromResult(new OrderPage(new List<Order>(), 0));
        }

        public Task AddAsync(Order order, CancellationToken cancellationToken)
        {
            Order = order;
            return Task.CompletedTask;
        }

        public Task AddOrderItemUnitsAsync(List<OrderItemUnit> units, CancellationToken cancellationToken)
        {
            AddOrderItemUnitsCallCount++;
            if (ThrowOnAddUnits)
            {
                throw new InvalidOperationException("Simulated unit persistence failure.");
            }

            PendingUnits.AddRange(units);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(Order order, CancellationToken cancellationToken)
        {
            UpdateCallCount++;
            if (ThrowOnUpdate)
            {
                throw new InvalidOperationException("Simulated order persistence failure.");
            }

            _pendingOrderStatus = order.Status;
            _pendingUpdatedAt = order.UpdatedAt;
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        public void CommitPendingChanges()
        {
            if (Order != null)
            {
                foreach (OrderItemUnit unit in PendingUnits)
                {
                    Order.Items.Single(item => item.ProductId == unit.ProductId).SerialNumbers.Add(unit.SerialNumber);
                }
            }
            PersistedUnits.AddRange(PendingUnits);
            AddedUnitCountOnLastCommit = PendingUnits.Count;
            PendingUnits.Clear();

            if (_pendingOrderStatus.HasValue)
            {
                PersistedOrderStatus = _pendingOrderStatus.Value;
                PersistedUpdatedAt = _pendingUpdatedAt;
            }

            _pendingOrderStatus = null;
            _pendingUpdatedAt = null;
        }

        public void RollbackPendingChanges()
        {
            PendingUnits.Clear();
            _pendingOrderStatus = null;
            _pendingUpdatedAt = null;
        }
    }

    private sealed class FakeExecuteAtomically : IExecuteAtomically
    {
        private readonly FakeOrderRepository _repository;
        private readonly SemaphoreSlim _transactionGate = new SemaphoreSlim(1, 1);

        public FakeExecuteAtomically(FakeOrderRepository repository)
        {
            _repository = repository;
        }

        public async Task<T> ExecuteAtomicallyAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken)
        {
            await _transactionGate.WaitAsync(cancellationToken);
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
                _transactionGate.Release();
            }
        }
    }

    private sealed class FakeOrderingInventory : IOrderingInventory
    {
        public List<OrderingProductSerial> ReservedUnits { get; set; } = new List<OrderingProductSerial>();
        public int ReserveCallCount { get; private set; }
        public int GetReservedUnitsCallCount { get; private set; }
        public int ReleaseCallCount { get; private set; }
        public int MarkUnitsSoldCallCount { get; private set; }

        public Task ReserveAsync(
            Guid orderId,
            List<OrderingInventoryItem> items,
            CancellationToken cancellationToken)
        {
            ReserveCallCount++;
            return Task.CompletedTask;
        }

        public Task AssignUnitsAsync(
            Guid orderId,
            List<OrderingProductSerial> units,
            CancellationToken cancellationToken)
        {
            GetReservedUnitsCallCount++;
            return Task.CompletedTask;
        }

        public Task ReleaseAsync(Guid orderId, CancellationToken cancellationToken)
        {
            ReleaseCallCount++;
            return Task.CompletedTask;
        }

        public Task MarkUnitsSoldAsync(
        Guid orderId,
            List<OrderingProductSerial> units,
            CancellationToken cancellationToken)
        {
            MarkUnitsSoldCallCount++;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeOrderingPayments : IOrderingPayments
    {
        private readonly OrderingPaymentSnapshot? _snapshot;

        public int GetLatestOrderPaymentCallCount { get; private set; }

        public FakeOrderingPayments(OrderingPaymentSnapshot? snapshot)
        {
            _snapshot = snapshot;
        }

        public Task<OrderingPaymentSnapshot?> GetLatestOrderPaymentAsync(
            Guid orderId,
            CancellationToken cancellationToken)
        {
            GetLatestOrderPaymentCallCount++;
            return Task.FromResult(_snapshot);
        }
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _now;

        public FixedTimeProvider(DateTimeOffset now)
        {
            _now = now;
        }

        public override DateTimeOffset GetUtcNow()
        {
            return _now;
        }
    }
}

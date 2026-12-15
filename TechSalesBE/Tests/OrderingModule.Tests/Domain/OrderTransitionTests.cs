using CommonModule.Domain.Exceptions;
using OrderingModule.Domain.Entities;
using OrderingModule.Domain.Enums;
using OrderingModule.Domain.Exceptions;
using Xunit;

namespace OrderingModule.Tests.Domain;

public sealed class OrderTransitionTests
{
    [Fact]
    public void TransitionTo_approves_pending_order_and_updates_timestamp()
    {
        DateTimeOffset createdAt = new DateTimeOffset(2026, 12, 5, 8, 0, 0, TimeSpan.Zero);
        DateTimeOffset updatedAt = createdAt.AddMinutes(5);
        Order order = CreatePendingOrder(createdAt);

        order.TransitionTo(OrderStatus.APPROVED, updatedAt);

        Assert.Equal(OrderStatus.APPROVED, order.Status);
        Assert.Equal(updatedAt, order.UpdatedAt);
        Assert.NotEqual(order.CreatedAt, order.UpdatedAt);
    }

    [Fact]
    public void TransitionTo_rejects_invalid_transition_without_changing_order()
    {
        DateTimeOffset createdAt = new DateTimeOffset(2026, 12, 5, 8, 0, 0, TimeSpan.Zero);
        DateTimeOffset attemptedUpdatedAt = createdAt.AddMinutes(5);
        Order order = CreatePendingOrder(createdAt);

        DomainException exception = Assert.Throws<DomainException>(() =>
            order.TransitionTo(OrderStatus.DELIVERED, attemptedUpdatedAt));

        Assert.Equal(DomainExceptionCode.INVALID_ORDER_STATUS_TRANSITION, exception.Code);
        Assert.Equal(DomainExceptionMessage.InvalidOrderStatusTransition, exception.Message);
        Assert.Equal(OrderStatus.PENDING, order.Status);
        Assert.Null(order.UpdatedAt);
    }

    private static Order CreatePendingOrder(DateTimeOffset createdAt)
    {
        Guid orderId = Guid.NewGuid();
        List<OrderItem> items = new List<OrderItem>
        {
            new OrderItem(orderId, Guid.NewGuid(), 100_000, 1)
        };

        return Order.Create(orderId, Guid.NewGuid(), items, 0, 0, "Địa chỉ giao hàng", createdAt);
    }
}

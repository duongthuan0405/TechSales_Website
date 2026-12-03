using CommonModule.Domain.Exceptions;
using OrderingModule.Domain.Enums;
using OrderingModule.Domain.Exceptions;
using OrderingModule.Domain.Rules;
using Xunit;

namespace OrderingModule.Tests.Domain;

public sealed class OrderLifecycleRulesTests
{
    [Theory]
    [InlineData("PENDING", "APPROVED")]
    [InlineData("PENDING", "CANCELLED")]
    [InlineData("APPROVED", "SHIPPING")]
    [InlineData("APPROVED", "CANCELLED")]
    [InlineData("SHIPPING", "DELIVERED")]
    public void CanTransition_accepts_allowed_transition(string currentStatusName, string targetStatusName)
    {
        OrderStatus currentStatus = Enum.Parse<OrderStatus>(currentStatusName);
        OrderStatus targetStatus = Enum.Parse<OrderStatus>(targetStatusName);

        Assert.True(OrderLifecycleRules.CanTransition(currentStatus, targetStatus));
        OrderLifecycleRules.EnsureCanTransition(currentStatus, targetStatus);
    }

    [Fact]
    public void CanTransition_rejects_all_other_defined_transitions()
    {
        foreach (OrderStatus currentStatus in Enum.GetValues<OrderStatus>())
        {
            foreach (OrderStatus targetStatus in Enum.GetValues<OrderStatus>())
            {
                if (IsAllowed(currentStatus, targetStatus))
                {
                    continue;
                }

                Assert.False(OrderLifecycleRules.CanTransition(currentStatus, targetStatus));
            }
        }
    }

    [Fact]
    public void EnsureCanTransition_rejects_all_other_defined_transitions_with_domain_exception()
    {
        foreach (OrderStatus currentStatus in Enum.GetValues<OrderStatus>())
        {
            foreach (OrderStatus targetStatus in Enum.GetValues<OrderStatus>())
            {
                if (IsAllowed(currentStatus, targetStatus))
                {
                    continue;
                }

                DomainException exception = Assert.Throws<DomainException>(() =>
                    OrderLifecycleRules.EnsureCanTransition(currentStatus, targetStatus));

                AssertInvalidTransition(exception);
            }
        }
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Undefined_status_values_are_rejected(bool invalidCurrentStatus, bool invalidTargetStatus)
    {
        OrderStatus currentStatus = invalidCurrentStatus ? (OrderStatus)int.MaxValue : OrderStatus.PENDING;
        OrderStatus targetStatus = invalidTargetStatus ? (OrderStatus)int.MaxValue : OrderStatus.APPROVED;

        Assert.False(OrderLifecycleRules.CanTransition(currentStatus, targetStatus));

        DomainException exception = Assert.Throws<DomainException>(() =>
            OrderLifecycleRules.EnsureCanTransition(currentStatus, targetStatus));

        AssertInvalidTransition(exception);
    }

    private static bool IsAllowed(OrderStatus currentStatus, OrderStatus targetStatus)
    {
        return (currentStatus, targetStatus) switch
        {
            (OrderStatus.PENDING, OrderStatus.APPROVED or OrderStatus.CANCELLED) => true,
            (OrderStatus.APPROVED, OrderStatus.SHIPPING or OrderStatus.CANCELLED) => true,
            (OrderStatus.SHIPPING, OrderStatus.DELIVERED) => true,
            _ => false
        };
    }

    private static void AssertInvalidTransition(DomainException exception)
    {
        Assert.Equal(DomainExceptionCode.INVALID_ORDER_STATUS_TRANSITION, exception.Code);
        Assert.Equal(DomainExceptionMessage.InvalidOrderStatusTransition, exception.Message);
    }
}

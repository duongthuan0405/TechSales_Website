using CommonModule.Domain.Exceptions;
using OrderingModule.Domain.Enums;
using OrderingModule.Domain.Exceptions;

namespace OrderingModule.Domain.Rules;

internal static class OrderLifecycleRules
{
    public static void EnsureCustomerCanCancel(OrderStatus status)
    {
        if (status != OrderStatus.PENDING)
        {
            throw new DomainException(DomainExceptionCode.INVALID_ORDER_STATUS_TRANSITION,
                DomainExceptionMessage.CustomerCancellationNotAllowed);
        }
    }
    public static void EnsureCanSuggestSerials(OrderStatus status)
    {
        if (status != OrderStatus.PENDING)
        {
            throw new DomainException(DomainExceptionCode.INVALID_ORDER_STATUS_TRANSITION, DomainExceptionMessage.InvalidOrderStatusTransition);
        }
    }
    public static bool CanTransition(OrderStatus currentStatus, OrderStatus targetStatus)
    {
        return (currentStatus, targetStatus) switch
        {
            (OrderStatus.PENDING, OrderStatus.APPROVED or OrderStatus.CANCELLED) => true,
            (OrderStatus.APPROVED, OrderStatus.SHIPPING or OrderStatus.CANCELLED) => true,
            (OrderStatus.SHIPPING, OrderStatus.DELIVERED) => true,
            _ => false
        };
    }

    public static void EnsureCanTransition(OrderStatus currentStatus, OrderStatus targetStatus)
    {
        if (!Enum.IsDefined(currentStatus)
            || !Enum.IsDefined(targetStatus)
            || !CanTransition(currentStatus, targetStatus))
        {
            throw new DomainException(
                DomainExceptionCode.INVALID_ORDER_STATUS_TRANSITION,
                DomainExceptionMessage.InvalidOrderStatusTransition);
        }
    }
}

using CommonModule.Domain.Exceptions;
using OrderingModule.Domain.Constants;
using OrderingModule.Domain.Entities;
using OrderingModule.Domain.Enums;
using OrderingModule.Domain.Exceptions;

namespace OrderingModule.Domain.Rules;

internal static class OrderItemUnitRules
{
    public static void EnsureSameAssignment(List<OrderItem> items, List<OrderItemUnit> requested)
    {
        HashSet<(Guid ProductId, string SerialNumber)> existing = items
            .SelectMany(item => item.SerialNumbers.Select(serial => (item.ProductId, serial))).ToHashSet();
        if (!existing.SetEquals(requested.Select(unit => (unit.ProductId, unit.SerialNumber))))
        {
            throw new DomainException(DomainExceptionCode.INVALID_ORDER_ITEM_UNIT, DomainExceptionMessage.ApprovedSerialsCannotChange);
        }
    }
    public static bool IsValidIdentity(Guid orderId, Guid productId, string? serialNumber)
    {
        return orderId != Guid.Empty
            && productId != Guid.Empty
            && IsValidSerialNumber(serialNumber);
    }

    public static bool IsValidSerialNumber(string? serialNumber)
    {
        return !string.IsNullOrWhiteSpace(serialNumber)
            && serialNumber.EnumerateRunes().Count() <= OrderItemUnitConstants.MaxSerialNumberLength;
    }

    public static void EnsureValidIdentity(Guid orderId, Guid productId, string? serialNumber)
    {
        if (!IsValidIdentity(orderId, productId, serialNumber))
        {
            throw new DomainException(
                DomainExceptionCode.INVALID_ORDER_ITEM_UNIT,
                DomainExceptionMessage.InvalidOrderItemUnit);
        }
    }

    public static void EnsureValidStatus(OrderItemStatus? status)
    {
        if (status.HasValue && !Enum.IsDefined(status.Value))
        {
            throw new DomainException(
                DomainExceptionCode.INVALID_ORDER_ITEM_UNIT_STATUS,
                DomainExceptionMessage.InvalidOrderItemUnitStatus);
        }
    }

    public static void EnsureProductMatches(Guid expectedProductId, OrderItemUnit? unit)
    {
        if (expectedProductId == Guid.Empty || unit == null)
        {
            throw new DomainException(
                DomainExceptionCode.INVALID_ORDER_ITEM_UNIT,
                DomainExceptionMessage.InvalidOrderItemUnit);
        }

        if (expectedProductId != unit.ProductId)
        {
            throw new DomainException(
                DomainExceptionCode.ORDER_ITEM_UNIT_PRODUCT_MISMATCH,
                DomainExceptionMessage.OrderItemUnitProductMismatch);
        }
    }

    public static void EnsureAssignedCountMatches(int quantity, int assignedCount)
    {
        if (quantity < 0 || assignedCount < 0 || quantity != assignedCount)
        {
            throw new DomainException(
                DomainExceptionCode.ORDER_ITEM_UNIT_COUNT_MISMATCH,
                DomainExceptionMessage.OrderItemUnitCountMismatch);
        }
    }

    public static void EnsureNoDuplicateSerials(List<OrderItemUnit>? units)
    {
        if (units == null)
        {
            throw new DomainException(
                DomainExceptionCode.INVALID_ORDER_ITEM_UNIT,
                DomainExceptionMessage.InvalidOrderItemUnit);
        }

        HashSet<(Guid ProductId, string SerialNumber)> seenUnits = new HashSet<(Guid ProductId, string SerialNumber)>();

        foreach (OrderItemUnit? unit in units)
        {
            if (unit == null)
            {
                throw new DomainException(
                    DomainExceptionCode.INVALID_ORDER_ITEM_UNIT,
                    DomainExceptionMessage.InvalidOrderItemUnit);
            }

            bool wasAdded = seenUnits.Add((unit.ProductId, unit.SerialNumber));
            if (!wasAdded)
            {
                throw new DomainException(
                    DomainExceptionCode.DUPLICATE_ORDER_ITEM_UNIT_SERIAL,
                    DomainExceptionMessage.DuplicateOrderItemUnitSerial);
            }
        }
    }
}

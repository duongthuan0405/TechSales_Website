using CommonModule.BusinessExceptions;
using CommonModule.Domain.Exceptions;
using MediatR;
using OrderingModule.Application.Exceptions;
using OrderingModule.Application.Ports;
using OrderingModule.Application.Repositories;
using OrderingModule.Application.Services;
using OrderingModule.Domain.Entities;
using OrderingModule.Domain.Enums;
using OrderingModule.Domain.Exceptions;
using OrderingModule.Domain.Rules;

namespace OrderingModule.Application.UseCases.ApproveOrder;

internal sealed class ApproveOrder_UCHandler : IRequestHandler<ApproveOrder_UCInput, ApproveOrder_UCOutput>
{
    private const string OnlineTransactionMethodType = "ONLINE";
    private const string CashTransactionMethodType = "CASH";
    private const string SuccessfulPaymentStatus = "SUCCESS";

    private readonly IOrderRepository _orders;
    private readonly IExecuteAtomically _executeAtomically;
    private readonly IOrderingInventory _inventory;
    private readonly IOrderingPayments _payments;
    private readonly TimeProvider _timeProvider;

    public ApproveOrder_UCHandler(
        IOrderRepository orders,
        IExecuteAtomically executeAtomically,
        IOrderingInventory inventory,
        IOrderingPayments payments,
        TimeProvider timeProvider)
    {
        _orders = orders;
        _executeAtomically = executeAtomically;
        _inventory = inventory;
        _payments = payments;
        _timeProvider = timeProvider;
    }

    public Task<ApproveOrder_UCOutput> Handle(
        ApproveOrder_UCInput request,
        CancellationToken cancellationToken)
    {
        return _executeAtomically.ExecuteAtomicallyAsync(async () =>
        {
            Order? order = await _orders.GetByIdForUpdateAsync(request.OrderId, cancellationToken);
            if (order == null)
            {
                throw new BusinessException(
                    BusinessExceptionCode.NOT_FOUND,
                    BusinessExceptionMessage.OrderNotFound);
            }

            if (order.Status == OrderStatus.APPROVED)
            {
                List<OrderItemUnit> repeatedUnits = CreateOrderItemUnits(order, request.Units);
                OrderItemUnitRules.EnsureSameAssignment(order.Items, repeatedUnits);
                return CreateOutput(order);
            }

            OrderLifecycleRules.EnsureCanTransition(order.Status, OrderStatus.APPROVED);

            OrderingPaymentSnapshot? payment = await _payments.GetLatestOrderPaymentAsync(
                order.Id,
                cancellationToken);
            if (!IsPaymentEligibleForApproval(payment))
            {
                throw new BusinessException(
                    BusinessExceptionCode.CONFLICT,
                    BusinessExceptionMessage.OrderPaymentNotEligibleForApproval);
            }

            List<OrderItemUnit> orderItemUnits = CreateOrderItemUnits(order, request.Units);
            List<OrderingProductSerial> selectedUnits = orderItemUnits
                .Select(unit => new OrderingProductSerial(unit.ProductId, unit.SerialNumber)).ToList();
            await _inventory.AssignUnitsAsync(order.Id, selectedUnits, cancellationToken);

            await _orders.AddOrderItemUnitsAsync(orderItemUnits, cancellationToken);
            order.TransitionTo(OrderStatus.APPROVED, _timeProvider.GetUtcNow(), request.ActorId);
            await _orders.UpdateAsync(order, cancellationToken);

            return CreateOutput(order, true);
        }, cancellationToken);
    }

    private static bool IsPaymentEligibleForApproval(OrderingPaymentSnapshot? payment)
    {
        if (payment == null || string.IsNullOrWhiteSpace(payment.TransactionMethodType))
        {
            return false;
        }

        string transactionMethodType = payment.TransactionMethodType.Trim();
        if (string.Equals(
            transactionMethodType,
            CashTransactionMethodType,
            StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!string.Equals(
            transactionMethodType,
            OnlineTransactionMethodType,
            StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(payment.PaymentStatus))
        {
            return false;
        }

        return string.Equals(
            payment.PaymentStatus.Trim(),
            SuccessfulPaymentStatus,
            StringComparison.OrdinalIgnoreCase);
    }

    private static List<OrderItemUnit> CreateOrderItemUnits(
        Order order,
        List<OrderingProductSerial> reservedUnits)
    {
        if (reservedUnits == null)
        {
            throw new DomainException(
                DomainExceptionCode.INVALID_ORDER_ITEM_UNIT,
                DomainExceptionMessage.InvalidOrderItemUnit);
        }

        int expectedUnitCount = 0;
        Dictionary<Guid, OrderItem> orderItemsByProductId = new Dictionary<Guid, OrderItem>();
        Dictionary<Guid, int> assignedCountByProductId = new Dictionary<Guid, int>();
        foreach (OrderItem item in order.Items)
        {
            expectedUnitCount = checked(expectedUnitCount + item.Quantity);
            orderItemsByProductId.Add(item.ProductId, item);
            assignedCountByProductId.Add(item.ProductId, 0);
        }

        OrderItemUnitRules.EnsureAssignedCountMatches(expectedUnitCount, reservedUnits.Count);

        List<OrderItemUnit> orderItemUnits = new List<OrderItemUnit>();
        foreach (OrderingProductSerial? reservedUnit in reservedUnits)
        {
            if (reservedUnit == null)
            {
                throw new DomainException(
                    DomainExceptionCode.INVALID_ORDER_ITEM_UNIT,
                    DomainExceptionMessage.InvalidOrderItemUnit);
            }

            OrderItemUnit orderItemUnit = OrderItemUnit.Create(
                order.Id,
                reservedUnit.ProductId,
                reservedUnit.SerialNumber?.Trim(),
                null);

            bool hasMatchingOrderItem = orderItemsByProductId.TryGetValue(
                orderItemUnit.ProductId,
                out OrderItem? orderItem);
            if (!hasMatchingOrderItem || orderItem == null)
            {
                throw new DomainException(
                    DomainExceptionCode.ORDER_ITEM_UNIT_PRODUCT_MISMATCH,
                    DomainExceptionMessage.OrderItemUnitProductMismatch);
            }

            OrderItemUnitRules.EnsureProductMatches(orderItem.ProductId, orderItemUnit);
            assignedCountByProductId[orderItemUnit.ProductId]++;
            orderItemUnits.Add(orderItemUnit);
        }

        foreach (OrderItem item in order.Items)
        {
            OrderItemUnitRules.EnsureAssignedCountMatches(
                item.Quantity,
                assignedCountByProductId[item.ProductId]);
        }

        OrderItemUnitRules.EnsureNoDuplicateSerials(orderItemUnits);
        return orderItemUnits;
    }

    private static ApproveOrder_UCOutput CreateOutput(Order order, bool changed = false)
    {
        return new ApproveOrder_UCOutput(order.Id, order.Status.ToString(), changed);
    }
}

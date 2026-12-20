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

namespace OrderingModule.Application.UseCases.ShipOrder;

internal sealed class ShipOrder_UCHandler : IRequestHandler<ShipOrder_UCInput, ShipOrder_UCOutput>
{
    private readonly IOrderRepository _orders;
    private readonly IExecuteAtomically _executeAtomically;
    private readonly IOrderingInventory _inventory;
    private readonly TimeProvider _timeProvider;

    public ShipOrder_UCHandler(
        IOrderRepository orders,
        IExecuteAtomically executeAtomically,
        IOrderingInventory inventory,
        TimeProvider timeProvider)
    {
        _orders = orders;
        _executeAtomically = executeAtomically;
        _inventory = inventory;
        _timeProvider = timeProvider;
    }

    public Task<ShipOrder_UCOutput> Handle(
        ShipOrder_UCInput request,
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

            if (order.Status == OrderStatus.SHIPPING)
            {
                return CreateOutput(order);
            }

            OrderLifecycleRules.EnsureCanTransition(order.Status, OrderStatus.SHIPPING);
            List<OrderingProductSerial> units = GetAssignedUnits(order);

            // Inventory commits independently. Sell is idempotent by OrderId and exact serial set,
            // so a retry can finish the local transition after an ambiguous/failed local commit.
            await _inventory.MarkUnitsSoldAsync(order.Id, units, cancellationToken);

            order.TransitionTo(OrderStatus.SHIPPING, _timeProvider.GetUtcNow(), request.ActorId,
                request.ShippingNote);
            await _orders.UpdateAsync(order, cancellationToken);

            return CreateOutput(order, true);
        }, cancellationToken);
    }

    private static List<OrderingProductSerial> GetAssignedUnits(Order order)
    {
        int expectedUnitCount = 0;
        List<OrderingProductSerial> units = new List<OrderingProductSerial>();
        List<OrderItemUnit> validatedUnits = new List<OrderItemUnit>();

        foreach (OrderItem item in order.Items)
        {
            expectedUnitCount = checked(expectedUnitCount + item.Quantity);
            OrderItemUnitRules.EnsureAssignedCountMatches(item.Quantity, item.SerialNumbers.Count);

            foreach (string serialNumber in item.SerialNumbers)
            {
                OrderItemUnit unit = OrderItemUnit.Create(order.Id, item.ProductId, serialNumber, null);
                validatedUnits.Add(unit);
                units.Add(new OrderingProductSerial(unit.ProductId, unit.SerialNumber));
            }
        }

        OrderItemUnitRules.EnsureAssignedCountMatches(expectedUnitCount, units.Count);
        OrderItemUnitRules.EnsureNoDuplicateSerials(validatedUnits);
        return units;
    }

    private static ShipOrder_UCOutput CreateOutput(Order order, bool changed = false)
    {
        return new ShipOrder_UCOutput(order.Id, order.Status.ToString(), changed);
    }
}

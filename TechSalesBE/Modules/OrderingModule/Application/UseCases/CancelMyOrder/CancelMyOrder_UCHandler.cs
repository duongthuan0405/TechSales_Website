using Microsoft.Extensions.Logging;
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

namespace OrderingModule.Application.UseCases.CancelMyOrder;

internal sealed class CancelMyOrder_UCHandler : IRequestHandler<CancelMyOrder_UCInput, CancelMyOrder_UCOutput>
{
    private readonly IOrderRepository _orders;
    private readonly IExecuteAtomically _executeAtomically;
    private readonly IOrderingInventory _inventory;
    private readonly IOrderingPromotions _promotions;
    private readonly TimeProvider _timeProvider;
    private readonly IOrderingCancellationPayments _cancellationPayments;
    private readonly ILogger<CancelMyOrder_UCHandler> _logger;

    public CancelMyOrder_UCHandler(
        IOrderRepository orders,
        IExecuteAtomically executeAtomically,
        IOrderingInventory inventory,
        IOrderingPromotions promotions,
        TimeProvider timeProvider, IOrderingCancellationPayments cancellationPayments,
        ILogger<CancelMyOrder_UCHandler> logger)
    {
        _orders = orders;
        _executeAtomically = executeAtomically;
        _inventory = inventory;
        _promotions = promotions;
        _timeProvider = timeProvider;
        _cancellationPayments = cancellationPayments;
        _logger = logger;
    }

    public async Task<CancelMyOrder_UCOutput> Handle(
        CancelMyOrder_UCInput request,
        CancellationToken cancellationToken)
    {
        CancelMyOrder_UCOutput output = await _executeAtomically.ExecuteAtomicallyAsync(async () =>
        {
            Order? order = await _orders.GetByIdForUpdateAsync(request.OrderId, cancellationToken);
            if (order == null)
            {
                throw new BusinessException(
                    BusinessExceptionCode.NOT_FOUND,
                    BusinessExceptionMessage.OrderNotFound);
            }

            if (!OrderReadRules.IsOwnedBy(order.UserId, request.ActorId))
            {
                throw new BusinessException(
                    BusinessExceptionCode.FORBIDDEN,
                    BusinessExceptionMessage.OrderNotOwned);
            }

            if (order.Status == OrderStatus.CANCELLED)
            {
                return CreateOutput(order);
            }

            OrderLifecycleRules.EnsureCanTransition(order.Status, OrderStatus.CANCELLED);
            if (order.Status != OrderStatus.PENDING)
            {
                throw new DomainException(
                    DomainExceptionCode.INVALID_ORDER_STATUS_TRANSITION,
                    DomainExceptionMessage.InvalidOrderStatusTransition);
            }

            await _inventory.ReleaseAsync(order.Id, cancellationToken);
            await _promotions.RestoreUsageAsync(order.Id, cancellationToken);

            order.TransitionTo(OrderStatus.CANCELLED, _timeProvider.GetUtcNow());
            await _orders.UpdateAsync(order, cancellationToken);

            return CreateOutput(order);
        }, cancellationToken);
        try
        {
            await _cancellationPayments.ReconcileAsync(request.OrderId, cancellationToken);
        }
        catch (Exception error)
        {
            // Cancellation is already committed. The reconciliation worker retries from persisted data.
            _logger.LogError(error, "Order {OrderId} cancelled; payment reconciliation will retry.", request.OrderId);
        }
        return output;
    }

    private static CancelMyOrder_UCOutput CreateOutput(Order order)
    {
        return new CancelMyOrder_UCOutput(order.Id, order.Status.ToString());
    }
}

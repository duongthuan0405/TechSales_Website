using Microsoft.Extensions.Logging;
using CommonModule.BusinessExceptions;
using MediatR;
using OrderingModule.Application.Exceptions;
using OrderingModule.Application.Ports;
using OrderingModule.Application.Repositories;
using OrderingModule.Application.Services;
using OrderingModule.Domain.Entities;
using OrderingModule.Domain.Enums;
using OrderingModule.Domain.Rules;

namespace OrderingModule.Application.UseCases.CancelOrderForManagement;

internal sealed class CancelOrderForManagement_UCHandler :
    IRequestHandler<CancelOrderForManagement_UCInput, CancelOrderForManagement_UCOutput>
{
    private readonly IOrderRepository _orders;
    private readonly IExecuteAtomically _executeAtomically;
    private readonly IOrderingInventory _inventory;
    private readonly IOrderingPromotions _promotions;
    private readonly TimeProvider _timeProvider;
    private readonly IOrderingCancellationPayments _cancellationPayments;
    private readonly ILogger<CancelOrderForManagement_UCHandler> _logger;

    public CancelOrderForManagement_UCHandler(
        IOrderRepository orders,
        IExecuteAtomically executeAtomically,
        IOrderingInventory inventory,
        IOrderingPromotions promotions,
        TimeProvider timeProvider, IOrderingCancellationPayments cancellationPayments,
        ILogger<CancelOrderForManagement_UCHandler> logger)
    {
        _orders = orders;
        _executeAtomically = executeAtomically;
        _inventory = inventory;
        _promotions = promotions;
        _timeProvider = timeProvider;
        _cancellationPayments = cancellationPayments;
        _logger = logger;
    }

    public async Task<CancelOrderForManagement_UCOutput> Handle(
        CancelOrderForManagement_UCInput request,
        CancellationToken cancellationToken)
    {
        CancelOrderForManagement_UCOutput output = await _executeAtomically.ExecuteAtomicallyAsync(async () =>
        {
            Order? order = await _orders.GetByIdForUpdateAsync(request.OrderId, cancellationToken);
            if (order == null)
            {
                throw new BusinessException(
                    BusinessExceptionCode.NOT_FOUND,
                    BusinessExceptionMessage.OrderNotFound);
            }

            if (order.Status == OrderStatus.CANCELLED)
            {
                return CreateOutput(order);
            }

            OrderLifecycleRules.EnsureCanTransition(order.Status, OrderStatus.CANCELLED);

            // ReleaseAsync uses OrderId to release reserved stock and any serials assigned to it.
            // The single call also covers serials assigned after approval.
            await _inventory.ReleaseAsync(order.Id, cancellationToken);
            await _promotions.RestoreUsageAsync(order.Id, cancellationToken);

            order.TransitionTo(OrderStatus.CANCELLED, _timeProvider.GetUtcNow(), request.ActorId);
            await _orders.UpdateAsync(order, cancellationToken);

            return CreateOutput(order, true);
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

    private static CancelOrderForManagement_UCOutput CreateOutput(Order order, bool changed = false)
    {
        return new CancelOrderForManagement_UCOutput(order.Id, order.Status.ToString(), changed);
    }
}

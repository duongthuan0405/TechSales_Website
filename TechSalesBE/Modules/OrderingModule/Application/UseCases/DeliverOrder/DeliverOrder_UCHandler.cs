using CommonModule.BusinessExceptions;
using MediatR;
using OrderingModule.Application.Exceptions;
using OrderingModule.Application.Repositories;
using OrderingModule.Application.Services;
using OrderingModule.Domain.Entities;
using OrderingModule.Domain.Enums;
using OrderingModule.Domain.Rules;

namespace OrderingModule.Application.UseCases.DeliverOrder;

internal sealed class DeliverOrder_UCHandler : IRequestHandler<DeliverOrder_UCInput, DeliverOrder_UCOutput>
{
    private readonly IOrderRepository _orders;
    private readonly IExecuteAtomically _executeAtomically;
    private readonly TimeProvider _timeProvider;

    public DeliverOrder_UCHandler(
        IOrderRepository orders,
        IExecuteAtomically executeAtomically,
        TimeProvider timeProvider)
    {
        _orders = orders;
        _executeAtomically = executeAtomically;
        _timeProvider = timeProvider;
    }

    public Task<DeliverOrder_UCOutput> Handle(
        DeliverOrder_UCInput request,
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

            if (order.Status == OrderStatus.DELIVERED)
            {
                return CreateOutput(order);
            }

            OrderLifecycleRules.EnsureCanTransition(order.Status, OrderStatus.DELIVERED);
            order.TransitionTo(OrderStatus.DELIVERED, _timeProvider.GetUtcNow(), request.ActorId);
            await _orders.UpdateAsync(order, cancellationToken);

            return CreateOutput(order, true);
        }, cancellationToken);
    }

    private static DeliverOrder_UCOutput CreateOutput(Order order, bool changed = false)
    {
        return new DeliverOrder_UCOutput(order.Id, order.Status.ToString(), changed);
    }
}

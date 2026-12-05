using MediatR;
using OrderingModule.Application.Repositories;
using OrderingModule.Domain.Entities;
using OrderingModule.Domain.Rules;

namespace OrderingModule.Application.UseCases.Orders.CheckOrderPayment;

internal sealed class CheckOrderPayment_UCHandler : IRequestHandler<CheckOrderPayment_UCInput, CheckOrderPayment_UCOutput>
{
    private readonly IOrderRepository _orders;

    public CheckOrderPayment_UCHandler(IOrderRepository orders)
    {
        _orders = orders;
    }

    public async Task<CheckOrderPayment_UCOutput> Handle(
        CheckOrderPayment_UCInput input, CancellationToken cancellationToken)
    {
        Order? order = await _orders.GetByIdAsync(input.OrderId, cancellationToken);
        if (order == null)
        {
            return new CheckOrderPayment_UCOutput(OrderPaymentLookupOutcome.NotFound);
        }

        if (!OrderReadRules.IsOwnedBy(order.UserId, input.CustomerId))
        {
            return new CheckOrderPayment_UCOutput(OrderPaymentLookupOutcome.NotOwned);
        }

        return new CheckOrderPayment_UCOutput(OrderPaymentLookupOutcome.Found,
            order.Id, order.UserId, order.TotalAmount, order.Status);
    }
}

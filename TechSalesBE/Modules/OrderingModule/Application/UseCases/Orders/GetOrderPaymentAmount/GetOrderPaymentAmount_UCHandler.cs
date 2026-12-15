using MediatR;
using OrderingModule.Application.Repositories;
using OrderingModule.Domain.Enums;

namespace OrderingModule.Application.UseCases.Orders.GetOrderPaymentAmount;

internal sealed class GetOrderPaymentAmount_UCHandler : IRequestHandler<GetOrderPaymentAmount_UCInput, GetOrderPaymentAmount_UCOutput>
{
    private readonly IOrderRepository _orders;

    public GetOrderPaymentAmount_UCHandler(IOrderRepository orders)
    {
        _orders = orders;
    }

    public async Task<GetOrderPaymentAmount_UCOutput> Handle(GetOrderPaymentAmount_UCInput input, CancellationToken cancellationToken)
    {
        var order = await _orders.GetByIdAsync(input.OrderId, cancellationToken);
        if (order == null || !OrderingModule.Domain.Rules.OrderReadRules.CanTakePayment(order.Status))
        {
            return new GetOrderPaymentAmount_UCOutput(null);
        }
        return new GetOrderPaymentAmount_UCOutput(order.TotalAmount);
    }
}

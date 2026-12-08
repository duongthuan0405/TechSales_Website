using OrderingModule.Application.UseCases.Orders.GetOrderPaymentAmount;
using MediatR;
using OrderingModule.Application.UseCases.Orders.CheckOrderPayment;
using OrderingModule.Contracts;
using OrderingModule.Domain.Enums;

namespace OrderingModule.Application.Services;

internal sealed class OrderPaymentQuery : IOrderPaymentQuery
{
    private readonly ISender _sender;

    public OrderPaymentQuery(ISender sender)
    {
        _sender = sender;
    }

    public async Task<long?> GetAmountAsync(Guid orderId, CancellationToken cancellationToken = default)
    {
        var output = await _sender.Send(new GetOrderPaymentAmount_UCInput(orderId), cancellationToken);
        return output.Amount;
    }
    public async Task<OrderPaymentQueryResult> CheckAsync(
        Guid orderId, Guid customerId, CancellationToken cancellationToken = default)
    {
        CheckOrderPayment_UCInput input = new CheckOrderPayment_UCInput(orderId, customerId);
        CheckOrderPayment_UCOutput output = await _sender.Send(input, cancellationToken);
        if (output.Outcome == OrderPaymentLookupOutcome.NotFound)
        {
            return new OrderPaymentQueryResult(OrderPaymentQueryStatus.NotFound, null);
        }

        if (output.Outcome == OrderPaymentLookupOutcome.NotOwned)
        {
            return new OrderPaymentQueryResult(OrderPaymentQueryStatus.NotOwned, null);
        }

        OrderPaymentState state = output.Status switch
        {
            OrderStatus.PENDING => OrderPaymentState.Pending,
            OrderStatus.APPROVED => OrderPaymentState.Approved,
            OrderStatus.SHIPPING => OrderPaymentState.Shipping,
            OrderStatus.DELIVERED => OrderPaymentState.Delivered,
            OrderStatus.CANCELLED => OrderPaymentState.Cancelled,
            _ => throw new ArgumentOutOfRangeException(nameof(output.Status))
        };
        OrderPaymentSnapshot snapshot = new OrderPaymentSnapshot(
            output.OrderId!.Value, output.CustomerId!.Value, output.TotalAmount!.Value, state);
        return new OrderPaymentQueryResult(OrderPaymentQueryStatus.Found, snapshot);
    }
}

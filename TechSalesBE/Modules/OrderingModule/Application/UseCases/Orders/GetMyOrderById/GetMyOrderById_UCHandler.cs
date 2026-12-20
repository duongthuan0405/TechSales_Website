using CommonModule.BusinessExceptions;
using MediatR;
using OrderingModule.Application.Exceptions;
using OrderingModule.Application.Repositories;
using OrderingModule.Domain.Entities;
using OrderingModule.Domain.Rules;

namespace OrderingModule.Application.UseCases.Orders.GetMyOrderById;

internal sealed class GetMyOrderById_UCHandler : IRequestHandler<GetMyOrderById_UCInput, GetMyOrderById_UCOutput>
{
    private readonly IOrderRepository _orders;

    public GetMyOrderById_UCHandler(IOrderRepository orders)
    {
        _orders = orders;
    }

    public async Task<GetMyOrderById_UCOutput> Handle(GetMyOrderById_UCInput input, CancellationToken cancellationToken)
    {
        Order? order = await _orders.GetByIdAsync(input.OrderId, cancellationToken);
        if (order == null)
        {
            throw new BusinessException(BusinessExceptionCode.NOT_FOUND, BusinessExceptionMessage.OrderNotFound);
        }

        if (!OrderReadRules.IsOwnedBy(order.UserId, input.CustomerId))
        {
            throw new BusinessException(BusinessExceptionCode.FORBIDDEN, BusinessExceptionMessage.OrderNotOwned);
        }

        bool showSerials = OrderReadRules.CanCustomerViewSerials(order.Status);
        List<GetMyOrderById_Item> items = new List<GetMyOrderById_Item>();
        foreach (OrderItem item in order.Items)
        {
            List<string> serials = new List<string>();
            if (showSerials)
            {
                serials = item.SerialNumbers.ToList();
            }

            items.Add(new GetMyOrderById_Item(item.ProductId, item.Price, item.Quantity, serials));
        }

        return new GetMyOrderById_UCOutput(order.Id, order.Status.ToString(), order.TotalProductAmount,
            order.ShippingFee, order.DiscountAmount, order.TotalAmount, order.ShippingAddressSnapshot,
            order.CreatedAt, order.UpdatedAt, items, order.ApprovedBy, order.ApprovedAt,
            order.ShippedBy, order.ShippedAt, order.DeliveredBy, order.DeliveredAt,
            order.CancelledBy, order.CancelledAt, order.ShippingNote);
    }
}

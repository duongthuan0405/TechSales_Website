using CommonModule.BusinessExceptions;
using MediatR;
using OrderingModule.Application.Exceptions;
using OrderingModule.Application.Repositories;
using OrderingModule.Domain.Entities;

namespace OrderingModule.Application.UseCases.Orders.GetOrderByIdForManagement;

internal sealed class GetOrderByIdForManagement_UCHandler
    : IRequestHandler<GetOrderByIdForManagement_UCInput, GetOrderByIdForManagement_UCOutput>
{
    private readonly IOrderRepository _orders;

    public GetOrderByIdForManagement_UCHandler(IOrderRepository orders)
    {
        _orders = orders;
    }

    public async Task<GetOrderByIdForManagement_UCOutput> Handle(
        GetOrderByIdForManagement_UCInput input, CancellationToken cancellationToken)
    {
        Order? order = await _orders.GetByIdAsync(input.OrderId, cancellationToken);
        if (order == null)
        {
            throw new BusinessException(BusinessExceptionCode.NOT_FOUND, BusinessExceptionMessage.OrderNotFound);
        }

        List<GetOrderByIdForManagement_Item> items = order.Items.Select(item => new GetOrderByIdForManagement_Item(
            item.ProductId, item.Price, item.Quantity, item.SerialNumbers.ToList())).ToList();
        return new GetOrderByIdForManagement_UCOutput(order.Id, order.UserId, order.Status.ToString(),
            order.TotalProductAmount, order.ShippingFee, order.DiscountAmount, order.TotalAmount,
            order.ShippingAddressSnapshot, order.CreatedAt, order.UpdatedAt, items,
            order.ApprovedBy, order.ApprovedAt, order.ShippedBy, order.ShippedAt,
            order.DeliveredBy, order.DeliveredAt, order.CancelledBy, order.CancelledAt,
            order.ShippingNote);
    }
}

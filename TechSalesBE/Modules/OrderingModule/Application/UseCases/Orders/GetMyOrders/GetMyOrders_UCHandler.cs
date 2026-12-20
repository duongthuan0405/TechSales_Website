using MediatR;
using OrderingModule.Application.Repositories;
using OrderingModule.Domain.Rules;

namespace OrderingModule.Application.UseCases.Orders.GetMyOrders;

internal sealed class GetMyOrders_UCHandler : IRequestHandler<GetMyOrders_UCInput, GetMyOrders_UCOutput>
{
    private readonly IOrderRepository _orders;

    public GetMyOrders_UCHandler(IOrderRepository orders)
    {
        _orders = orders;
    }

    public async Task<GetMyOrders_UCOutput> Handle(GetMyOrders_UCInput input, CancellationToken cancellationToken)
    {
        OrderQueryFilter filter = new OrderQueryFilter(null, input.CustomerId, OrderReadRules.ParseStatus(input.Status),
            null, null, input.PageNumber, input.PageSize);
        OrderPage page = await _orders.GetPageAsync(filter, cancellationToken);
        List<GetMyOrders_Order> items = page.Items.Select(order => new GetMyOrders_Order(
            order.Id, order.Status.ToString(), order.TotalProductAmount, order.ShippingFee, order.DiscountAmount,
            order.TotalAmount, order.CreatedAt, order.UpdatedAt,
            order.Items.Select(item => new GetMyOrders_Item(item.ProductId, item.Price, item.Quantity)).ToList())).ToList();
        return new GetMyOrders_UCOutput(items, page.TotalCount, input.PageNumber, input.PageSize);
    }
}

using MediatR;
using OrderingModule.Application.Repositories;
using OrderingModule.Domain.Rules;

namespace OrderingModule.Application.UseCases.Orders.GetOrdersForManagement;

internal sealed class GetOrdersForManagement_UCHandler
    : IRequestHandler<GetOrdersForManagement_UCInput, GetOrdersForManagement_UCOutput>
{
    private readonly IOrderRepository _orders;

    public GetOrdersForManagement_UCHandler(IOrderRepository orders)
    {
        _orders = orders;
    }

    public async Task<GetOrdersForManagement_UCOutput> Handle(
        GetOrdersForManagement_UCInput input, CancellationToken cancellationToken)
    {
        OrderQueryFilter filter = new OrderQueryFilter(input.OrderId, input.CustomerId,
            OrderReadRules.ParseStatus(input.Status), input.From, input.To, input.PageNumber, input.PageSize);
        OrderPage page = await _orders.GetPageAsync(filter, cancellationToken);
        List<GetOrdersForManagement_Order> items = page.Items.Select(order => new GetOrdersForManagement_Order(
            order.Id, order.UserId, order.Status.ToString(), order.TotalProductAmount, order.ShippingFee,
            order.DiscountAmount, order.TotalAmount, order.CreatedAt, order.UpdatedAt,
            order.Items.Select(item => new GetOrdersForManagement_Item(item.ProductId, item.Price, item.Quantity)).ToList())).ToList();
        return new GetOrdersForManagement_UCOutput(items, page.TotalCount, input.PageNumber, input.PageSize);
    }
}

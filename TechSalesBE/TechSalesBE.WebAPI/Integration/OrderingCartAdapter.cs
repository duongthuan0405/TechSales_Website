using OrderingModule.Application.Ports;
using CartModule.Contracts;
namespace TechSalesBE.WebAPI.Integration;
internal sealed class OrderingCartAdapter : IOrderingCart
{
    private readonly IPurchasedCartItems _cart;
    public OrderingCartAdapter(IPurchasedCartItems cart)
    {
        _cart = cart;
    }
    public Task RemovePurchasedItemsAsync(Guid customerId, List<OrderingCartItem> items, CancellationToken cancellationToken)
    {
        return _cart.RemoveAsync(customerId, items.Select(item => new PurchasedCartItem(item.ProductId, item.Quantity)).ToList(), cancellationToken);
    }
}

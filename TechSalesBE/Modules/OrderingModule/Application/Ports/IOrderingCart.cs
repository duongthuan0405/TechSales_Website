namespace OrderingModule.Application.Ports;

public interface IOrderingCart
{
    Task RemovePurchasedItemsAsync(Guid customerId, List<OrderingCartItem> purchasedItems,
        CancellationToken cancellationToken);
}

public sealed record OrderingCartItem(Guid ProductId, int Quantity);

namespace CartModule.Contracts;

public interface IPurchasedCartItems
{
    Task RemoveAsync(Guid customerId, List<PurchasedCartItem> items, CancellationToken cancellationToken = default);
}

public sealed record PurchasedCartItem(Guid ProductId, int Quantity);

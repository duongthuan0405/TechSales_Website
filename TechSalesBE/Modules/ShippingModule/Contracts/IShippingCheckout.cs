namespace ShippingModule.Contracts;

public interface IShippingCheckout
{
    // Null means no active address owned by this customer; missing fee is an explicit error.
    Task<ShippingCheckoutSnapshot?> GetAsync(Guid customerId, Guid addressId, CancellationToken cancellationToken = default);
}

public sealed record ShippingCheckoutSnapshot(Guid AddressId, Guid CustomerId, string Address, long Fee);

namespace OrderingModule.Contracts;

public interface IOrderReturnPricing
{
    Task<OrderReturnPricingSnapshot?> GetAsync(Guid orderId, CancellationToken cancellationToken = default);
}

public sealed record OrderReturnPricingSnapshot(Guid OrderId, Guid CustomerId, string Status,
    long TotalProductAmount, long ShippingFee, long DiscountAmount, long TotalAmount,
    long? ProductDiscountAmount, List<OrderReturnLineSnapshot> Lines);

// Contains every serial originally delivered, including units subsequently returned or deactivated.
public sealed record OrderReturnLineSnapshot(Guid ProductId, long UnitPrice, int Quantity, List<string> DeliveredSerials);

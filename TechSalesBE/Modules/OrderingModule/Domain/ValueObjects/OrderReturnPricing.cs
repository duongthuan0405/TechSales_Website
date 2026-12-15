namespace OrderingModule.Domain.ValueObjects;

internal sealed record OrderReturnPricing(Guid OrderId, Guid CustomerId, string Status,
    long TotalProductAmount, long ShippingFee, long DiscountAmount, long TotalAmount,
    long? ProductDiscountAmount, List<OrderReturnLinePricing> Lines);

internal sealed record OrderReturnLinePricing(Guid ProductId, long UnitPrice, int Quantity, List<string> DeliveredSerials);

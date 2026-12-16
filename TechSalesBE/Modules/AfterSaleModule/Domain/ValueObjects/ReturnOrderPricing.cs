namespace AfterSaleModule.Domain.ValueObjects;

public sealed record ReturnOrderPricing(Guid OrderId, Guid CustomerId, string OrderStatus,
    long TotalProductAmount, long ShippingFee, long DiscountAmount, long TotalAmount,
    long? ProductDiscountAmount, List<ReturnOrderLinePricing> Lines);

public sealed record ReturnOrderLinePricing(Guid ProductId, long UnitPrice, int Quantity,
    List<string> DeliveredSerials, long? NetProductAmount = null);

internal sealed record ReturnUnitAmount(Guid ProductId, string SerialNumber, long Amount);

internal sealed record ReturnReviewRequestItem(Guid ItemId, string Decision,
    string? CheckingDescription, string? StockDisposition);

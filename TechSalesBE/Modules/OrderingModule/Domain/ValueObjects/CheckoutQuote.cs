namespace OrderingModule.Domain.ValueObjects;

internal sealed record CheckoutQuote(List<CheckoutLine> Items, string ShippingAddressSnapshot,
    long TotalProductAmount, long ShippingFee, long DiscountAmount, long TotalAmount, Guid? VoucherId,
    long? ProductDiscountAmount = null);

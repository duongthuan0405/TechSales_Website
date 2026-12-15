namespace OrderingModule.Application.UseCases.Orders.PreviewCheckout;

internal sealed record PreviewCheckout_UCOutput(List<PreviewCheckoutItemOutput> Items,
    string ShippingAddressSnapshot, long TotalProductAmount, long ShippingFee, long DiscountAmount, long TotalAmount);

internal sealed record PreviewCheckoutItemOutput(Guid ProductId, long Price, int Quantity);

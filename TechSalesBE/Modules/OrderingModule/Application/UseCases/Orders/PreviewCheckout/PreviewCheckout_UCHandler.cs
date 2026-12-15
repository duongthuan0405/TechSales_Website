using MediatR;
using OrderingModule.Application.Services;
using OrderingModule.Domain.ValueObjects;

namespace OrderingModule.Application.UseCases.Orders.PreviewCheckout;

internal sealed class PreviewCheckout_UCHandler : IRequestHandler<PreviewCheckout_UCInput, PreviewCheckout_UCOutput>
{
    private readonly CheckoutPreparation _preparation;

    public PreviewCheckout_UCHandler(CheckoutPreparation preparation)
    {
        _preparation = preparation;
    }

    public async Task<PreviewCheckout_UCOutput> Handle(PreviewCheckout_UCInput input, CancellationToken cancellationToken)
    {
        CheckoutQuote quote = await _preparation.PrepareAsync(input.CustomerId, input.Items, input.AddressId,
            input.VoucherCode, cancellationToken);
        List<PreviewCheckoutItemOutput> items = quote.Items
            .Select(item => new PreviewCheckoutItemOutput(item.ProductId, item.Price, item.Quantity)).ToList();
        return new PreviewCheckout_UCOutput(items, quote.ShippingAddressSnapshot, quote.TotalProductAmount,
            quote.ShippingFee, quote.DiscountAmount, quote.TotalAmount);
    }
}

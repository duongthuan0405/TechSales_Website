using CommonModule.BusinessExceptions;
using OrderingModule.Application.Exceptions;
using OrderingModule.Application.Ports;
using OrderingModule.Domain.Rules;
using OrderingModule.Domain.ValueObjects;

namespace OrderingModule.Application.Services;

internal sealed class CheckoutPreparation
{
    private readonly IOrderingProducts _products;
    private readonly IOrderingShipping _shipping;
    private readonly IOrderingPromotions _promotions;
    private readonly TimeProvider _clock;

    public CheckoutPreparation(IOrderingProducts products, IOrderingShipping shipping,
        IOrderingPromotions promotions, TimeProvider clock)
    {
        _products = products;
        _shipping = shipping;
        _promotions = promotions;
        _clock = clock;
    }

    public async Task<CheckoutQuote> PrepareAsync(Guid customerId, List<CheckoutRequestedItem>? requestedItems,
        Guid addressId, string? voucherCode, CancellationToken cancellationToken)
    {
        List<CheckoutRequestedItem> normalized = CheckoutRules.NormalizeItems(requestedItems);
        List<Guid> productIds = normalized.Select(item => item.ProductId).ToList();
        List<OrderingProduct> products = await _products.GetProductsAsync(productIds, cancellationToken);
        Dictionary<Guid, OrderingProduct> productsById = products.ToDictionary(product => product.ProductId);
        List<CheckoutLine> lines = new List<CheckoutLine>();
        foreach (CheckoutRequestedItem requested in normalized)
        {
            if (!productsById.TryGetValue(requested.ProductId, out OrderingProduct? product))
            {
                throw new BusinessException(BusinessExceptionCode.NOT_FOUND, BusinessExceptionMessage.CheckoutProductNotFound);
            }

            CheckoutRules.EnsureProductPurchasable(product.Status, product.Price);
            lines.Add(new CheckoutLine(product.ProductId, product.Price!.Value, requested.Quantity));
        }

        OrderingShippingQuote? shipping = await _shipping.GetQuoteAsync(customerId, addressId, cancellationToken);
        if (shipping == null)
        {
            throw new BusinessException(BusinessExceptionCode.NOT_FOUND, BusinessExceptionMessage.CheckoutAddressNotFound);
        }

        if (!CheckoutRules.IsAddressOwnedBy(customerId, shipping.OwnerId))
        {
            throw new BusinessException(BusinessExceptionCode.FORBIDDEN, BusinessExceptionMessage.CheckoutAddressNotOwned);
        }

        CheckoutRules.EnsureShippingValid(shipping.AddressSnapshot, shipping.Fee);
        long productAmount = CheckoutRules.GetProductAmount(lines);
        long discount = 0;
        long productDiscount = 0;
        Guid? voucherId = null;
        if (!string.IsNullOrWhiteSpace(voucherCode))
        {
            OrderingVoucher? voucher = await _promotions.GetVoucherAsync(voucherCode.Trim(), cancellationToken);
            if (voucher == null)
            {
                throw new BusinessException(BusinessExceptionCode.NOT_FOUND, BusinessExceptionMessage.CheckoutVoucherNotFound);
            }

            CheckoutVoucher policy = new CheckoutVoucher(voucher.Id, voucher.IsActive, voucher.StartsAt, voucher.EndsAt,
                voucher.RemainingUses, voucher.MinimumProductAmount, voucher.DiscountKind, voucher.DiscountValue,
                voucher.MaximumDiscountAmount, voucher.Scope);
            discount = CheckoutRules.GetDiscount(policy, productAmount, shipping.Fee, _clock.GetUtcNow());
            productDiscount = CheckoutRules.GetProductDiscount(policy.Scope, discount);
            voucherId = voucher.Id;
        }

        long totalAmount = CheckoutRules.GetTotalAmount(productAmount, shipping.Fee, discount);
        return new CheckoutQuote(lines, shipping.AddressSnapshot, productAmount, shipping.Fee, discount, totalAmount, voucherId, productDiscount);
    }
}

using CommonModule.Domain.Exceptions;
using OrderingModule.Domain.Constants;
using OrderingModule.Domain.Exceptions;
using OrderingModule.Domain.ValueObjects;

namespace OrderingModule.Domain.Rules;

internal static class CheckoutRules
{
    public static bool IsValidId(Guid id)
    {
        return id != Guid.Empty;
    }

    public static bool IsPositiveQuantity(int quantity)
    {
        return quantity > 0;
    }

    public static bool HasItems(List<CheckoutRequestedItem>? items)
    {
        return items != null && items.Count > 0;
    }

    public static List<CheckoutRequestedItem> NormalizeItems(List<CheckoutRequestedItem>? items)
    {
        if (!HasItems(items))
        {
            throw new DomainException(DomainExceptionCode.CheckoutInvalidItems, DomainExceptionMessage.CheckoutInvalidItems);
        }

        Dictionary<Guid, int> quantities = new Dictionary<Guid, int>();
        foreach (CheckoutRequestedItem item in items!)
        {
            if (!IsValidId(item.ProductId) || !IsPositiveQuantity(item.Quantity))
            {
                throw new DomainException(DomainExceptionCode.CheckoutInvalidItems, DomainExceptionMessage.CheckoutInvalidItems);
            }

            quantities.TryGetValue(item.ProductId, out int previousQuantity);
            if (item.Quantity > int.MaxValue - previousQuantity)
            {
                throw new DomainException(DomainExceptionCode.CheckoutQuantityOverflow, DomainExceptionMessage.CheckoutQuantityOverflow);
            }

            quantities[item.ProductId] = previousQuantity + item.Quantity;
        }

        return quantities.OrderBy(item => item.Key)
            .Select(item => new CheckoutRequestedItem(item.Key, item.Value)).ToList();
    }

    public static void EnsureProductPurchasable(string status, long? price)
    {
        if (status != CheckoutConstants.ActiveProductStatus)
        {
            throw new DomainException(DomainExceptionCode.CheckoutProductUnavailable, DomainExceptionMessage.CheckoutProductUnavailable);
        }

        if (!price.HasValue || price.Value < 0)
        {
            throw new DomainException(DomainExceptionCode.CheckoutProductUnpriced, DomainExceptionMessage.CheckoutProductUnpriced);
        }
    }

    public static bool IsAddressOwnedBy(Guid customerId, Guid ownerId)
    {
        return customerId == ownerId;
    }

    public static void EnsureShippingValid(string snapshot, long fee)
    {
        if (string.IsNullOrWhiteSpace(snapshot) || fee < 0)
        {
            throw new DomainException(DomainExceptionCode.CheckoutInvalidShipping, DomainExceptionMessage.CheckoutInvalidShipping);
        }
    }

    public static long GetProductAmount(List<CheckoutLine> items)
    {
        try
        {
            long amount = 0;
            foreach (CheckoutLine item in items)
            {
                amount = checked(amount + checked(item.Price * item.Quantity));
            }

            return amount;
        }
        catch (OverflowException exception)
        {
            throw new DomainException(DomainExceptionCode.CheckoutAmountOverflow, DomainExceptionMessage.CheckoutAmountOverflow, exception);
        }
    }

    public static long GetDiscount(CheckoutVoucher voucher, long productAmount, long shippingFee, DateTimeOffset now)
    {
        if (!voucher.IsActive)
        {
            throw new DomainException(DomainExceptionCode.CheckoutInvalidVoucher, DomainExceptionMessage.CheckoutVoucherInactive);
        }

        if (now < voucher.StartsAt || now >= voucher.EndsAt)
        {
            throw new DomainException(DomainExceptionCode.CheckoutInvalidVoucher, DomainExceptionMessage.CheckoutVoucherOutsidePeriod);
        }

        if (voucher.RemainingUses <= 0)
        {
            throw new DomainException(DomainExceptionCode.CheckoutInvalidVoucher, DomainExceptionMessage.CheckoutVoucherExhausted);
        }

        if (productAmount < voucher.MinimumProductAmount)
        {
            throw new DomainException(DomainExceptionCode.CheckoutInvalidVoucher, DomainExceptionMessage.CheckoutVoucherMinimumNotMet);
        }

        if (voucher.MinimumProductAmount < 0 || voucher.DiscountValue < 0
            || (voucher.MaximumDiscountAmount.HasValue && voucher.MaximumDiscountAmount.Value < 0))
        {
            throw new DomainException(DomainExceptionCode.CheckoutInvalidVoucher, DomainExceptionMessage.CheckoutVoucherInvalidPolicy);
        }

        long eligibleAmount;
        if (voucher.Scope == CheckoutConstants.ProductDiscountScope)
        {
            eligibleAmount = productAmount;
        }
        else if (voucher.Scope == CheckoutConstants.ShippingDiscountScope)
        {
            eligibleAmount = shippingFee;
        }
        else
        {
            throw new DomainException(DomainExceptionCode.CheckoutInvalidVoucher, DomainExceptionMessage.CheckoutVoucherInvalidPolicy);
        }

        long discount;
        if (voucher.DiscountKind == CheckoutConstants.FixedDiscountKind)
        {
            discount = Math.Min(voucher.DiscountValue, eligibleAmount);
        }
        else if (voucher.DiscountKind == CheckoutConstants.PercentageDiscountKind
            && voucher.DiscountValue <= CheckoutConstants.PercentageDenominator)
        {
            // Tách phép nhân để phần trăm hợp lệ không tràn khi giá trị đơn gần long.MaxValue.
            discount = (eligibleAmount / CheckoutConstants.PercentageDenominator * voucher.DiscountValue)
                + (eligibleAmount % CheckoutConstants.PercentageDenominator * voucher.DiscountValue
                    / CheckoutConstants.PercentageDenominator);
        }
        else
        {
            throw new DomainException(DomainExceptionCode.CheckoutInvalidVoucher, DomainExceptionMessage.CheckoutVoucherInvalidPolicy);
        }

        if (voucher.MaximumDiscountAmount.HasValue)
        {
            discount = Math.Min(discount, voucher.MaximumDiscountAmount.Value);
        }

        return discount;
    }

    public static long GetTotalAmount(long productAmount, long shippingFee, long discountAmount)
    {
        try
        {
            return checked(checked(productAmount + shippingFee) - discountAmount);
        }
        catch (OverflowException exception)
        {
            throw new DomainException(DomainExceptionCode.CheckoutAmountOverflow, DomainExceptionMessage.CheckoutAmountOverflow, exception);
        }
    }

    public static long GetProductDiscount(string scope, long discountAmount)
    {
        if (scope == CheckoutConstants.ProductDiscountScope)
        {
            return discountAmount;
        }
        if (scope == CheckoutConstants.ShippingDiscountScope)
        {
            return 0;
        }
        throw new DomainException(DomainExceptionCode.CheckoutInvalidVoucher, DomainExceptionMessage.CheckoutVoucherInvalidPolicy);
    }
}

using CommonModule.Domain.Exceptions;
using OrderingModule.Domain.Entities;
using OrderingModule.Domain.Exceptions;

namespace OrderingModule.Domain.Rules;

internal static class OrderRules
{
    public const int ShippingNoteMaxLength = 500;

    public static string? NormalizeShippingNote(string? note)
    {
        string? normalized = note?.Trim();
        if (string.IsNullOrEmpty(normalized)) return null;
        if (normalized.Length > ShippingNoteMaxLength)
            throw new DomainException(DomainExceptionCode.InvalidShippingNote, DomainExceptionMessage.InvalidShippingNote);
        return normalized;
    }

    public static bool ValidId(Guid id)
    {
        return id != Guid.Empty;
    }

    public static void EnsureValidId(Guid id)
    {
        if (!ValidId(id))
        {
            throw new DomainException(DomainExceptionCode.InvalidId, DomainExceptionMessage.InvalidId);
        }
    }

    public static void EnsureItemAmounts(long price, int quantity)
    {
        if (price < 0 || quantity <= 0)
        {
            throw new DomainException(DomainExceptionCode.InvalidAmount, DomainExceptionMessage.InvalidAmount);
        }
    }

    public static void EnsureSnapshot(string snapshot)
    {
        if (string.IsNullOrWhiteSpace(snapshot))
        {
            throw new DomainException(DomainExceptionCode.InvalidSnapshot, DomainExceptionMessage.InvalidSnapshot);
        }
    }

    public static void EnsureNonEmptyItems(List<OrderItem> items)
    {
        if (items.Count == 0)
        {
            throw new DomainException(DomainExceptionCode.InvalidItems, DomainExceptionMessage.InvalidItems);
        }
    }

    public static void EnsureItemsBelongToOrder(Guid orderId, List<OrderItem> items)
    {
        HashSet<Guid> products = new HashSet<Guid>();
        foreach (OrderItem item in items)
        {
            if (item.OrderId != orderId || !products.Add(item.ProductId))
            {
                throw new DomainException(DomainExceptionCode.InvalidItems, DomainExceptionMessage.InvalidItems);
            }
        }
    }

    public static long GetProductAmount(List<OrderItem> items)
    {
        try
        {
            long amount = 0;
            foreach (OrderItem item in items)
            {
                amount = checked(amount + checked(item.Price * item.Quantity));
            }

            return amount;
        }
        catch (OverflowException error)
        {
            throw new DomainException(DomainExceptionCode.AmountOverflow, DomainExceptionMessage.AmountOverflow, error);
        }
    }

    public static long GetTotalAmount(long productAmount, long shippingFee, long discountAmount)
    {
        if (productAmount < 0 || shippingFee < 0 || discountAmount < 0)
        {
            throw new DomainException(DomainExceptionCode.InvalidAmount, DomainExceptionMessage.InvalidAmount);
        }

        try
        {
            long gross = checked(productAmount + shippingFee);
            if (discountAmount > gross)
            {
                throw new DomainException(DomainExceptionCode.InvalidAmount, DomainExceptionMessage.InvalidAmount);
            }

            return checked(gross - discountAmount);
        }
        catch (OverflowException error)
        {
            throw new DomainException(DomainExceptionCode.AmountOverflow, DomainExceptionMessage.AmountOverflow, error);
        }
    }

    public static void EnsureTotals(long productAmount, long shippingFee, long discountAmount, long totalAmount)
    {
        if (GetTotalAmount(productAmount, shippingFee, discountAmount) != totalAmount)
        {
            throw new DomainException(DomainExceptionCode.InvalidAmount, DomainExceptionMessage.InvalidAmount);
        }
    }

    public static void EnsureProductDiscount(long productAmount, long shippingFee, long discountAmount, long? productDiscountAmount)
    {
        if (productDiscountAmount.HasValue && (productDiscountAmount.Value < 0 || productDiscountAmount.Value > productAmount
            || productDiscountAmount.Value > discountAmount || discountAmount - productDiscountAmount.Value > shippingFee))
        {
            throw new DomainException(DomainExceptionCode.InvalidAmount, DomainExceptionMessage.InvalidAmount);
        }
    }
}

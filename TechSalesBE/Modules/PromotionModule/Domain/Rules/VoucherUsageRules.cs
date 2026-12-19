using CommonModule.Domain.Exceptions;
using PromotionModule.Domain.Enums;
using PromotionModule.Domain.Exceptions;

namespace PromotionModule.Domain.Rules;

internal static class VoucherUsageRules
{
    public static long GetDiscount(bool active, DateTimeOffset? startsAt, DateTimeOffset? endsAt,
        int? maximum, int used, long minimum, VoucherType type, long? value, long amount, DateTimeOffset now, long? maximumDiscountAmount = null)
    {
        if (!VoucherRules.ValidMaximumDiscount(type.ToString(), maximumDiscountAmount) || !active || !value.HasValue || value.Value <= 0 || amount < minimum || amount < 0
            || (startsAt.HasValue && now < startsAt.Value) || (endsAt.HasValue && now >= endsAt.Value)
            || (maximum.HasValue && used >= maximum.Value) || used == int.MaxValue)
        {
            throw new DomainException(DomainExceptionCode.INVALID_VOUCHER, DomainExceptionMessage.InvalidVoucher);
        }

        if (type == VoucherType.FIXED)
        {
            return Math.Min(value.Value, amount);
        }
        if (type != VoucherType.PERCENT || value.Value > 100)
        {
            throw new DomainException(DomainExceptionCode.INVALID_VOUCHER, DomainExceptionMessage.InvalidVoucher);
        }
        long discount = amount / 100 * value.Value + amount % 100 * value.Value / 100;
        return maximumDiscountAmount.HasValue ? Math.Min(discount, maximumDiscountAmount.Value) : discount;
    }
}

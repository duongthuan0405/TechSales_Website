namespace OrderingModule.Domain.Exceptions;

internal static partial class DomainExceptionCode
{
    public const string CheckoutInvalidItems = "ORDERING.INVALID_CHECKOUT_ITEMS";
    public const string CheckoutAmountOverflow = "ORDERING.AMOUNT_OVERFLOW";
    public const string CheckoutQuantityOverflow = "ORDERING.QUANTITY_OVERFLOW";
    public const string CheckoutProductUnavailable = "ORDERING.PRODUCT_UNAVAILABLE";
    public const string CheckoutProductUnpriced = "ORDERING.PRODUCT_UNPRICED";
    public const string CheckoutInvalidShipping = "ORDERING.INVALID_SHIPPING";
    public const string CheckoutInvalidVoucher = "ORDERING.INVALID_VOUCHER";
}

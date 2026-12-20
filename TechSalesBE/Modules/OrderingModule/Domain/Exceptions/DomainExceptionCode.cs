namespace OrderingModule.Domain.Exceptions;

internal static partial class DomainExceptionCode
{
    // OrderItemUnit và Order Lifecycle
    public const string INVALID_ORDER_ITEM_UNIT = "ORDERING.INVALID_ORDER_ITEM_UNIT";
    public const string INVALID_ORDER_ITEM_UNIT_STATUS = "ORDERING.INVALID_ORDER_ITEM_UNIT_STATUS";
    public const string ORDER_ITEM_UNIT_PRODUCT_MISMATCH = "ORDERING.ORDER_ITEM_UNIT_PRODUCT_MISMATCH";
    public const string ORDER_ITEM_UNIT_COUNT_MISMATCH = "ORDERING.ORDER_ITEM_UNIT_COUNT_MISMATCH";
    public const string DUPLICATE_ORDER_ITEM_UNIT_SERIAL = "ORDERING.DUPLICATE_ORDER_ITEM_UNIT_SERIAL";
    public const string INVALID_ORDER_STATUS_TRANSITION = "ORDERING.INVALID_ORDER_STATUS_TRANSITION";

    // Order và Checkout
    public const string InvalidId = "ORDERING.INVALID_ID";
    public const string InvalidItems = "ORDERING.INVALID_ITEMS";
    public const string InvalidAmount = "ORDERING.INVALID_AMOUNT";
    public const string AmountOverflow = "ORDERING.AMOUNT_OVERFLOW";
    public const string InvalidSnapshot = "ORDERING.INVALID_SNAPSHOT";
    public const string InvalidShippingNote = "ORDERING.INVALID_SHIPPING_NOTE";
}

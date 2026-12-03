namespace OrderingModule.Domain.Exceptions;

internal static partial class DomainExceptionCode
{
    public const string InvalidId = "ORDERING.INVALID_ID";
    public const string InvalidItems = "ORDERING.INVALID_ITEMS";
    public const string InvalidAmount = "ORDERING.INVALID_AMOUNT";
    public const string AmountOverflow = "ORDERING.AMOUNT_OVERFLOW";
    public const string InvalidSnapshot = "ORDERING.INVALID_SNAPSHOT";
}

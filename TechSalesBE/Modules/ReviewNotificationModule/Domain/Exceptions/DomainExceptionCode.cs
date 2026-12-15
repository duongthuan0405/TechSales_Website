namespace ReviewNotificationModule.Domain.Exceptions;

internal static class DomainExceptionCode
{
    public const string INVALID_ID = "REVIEW.INVALID_ID";
    public const string INVALID_RATING = "REVIEW.INVALID_RATING";
    public const string INVALID_COMMENT = "REVIEW.INVALID_COMMENT";
    public const string NOT_REVIEW_OWNER = "REVIEW.NOT_REVIEW_OWNER";
    public const string REVIEW_NOT_EDITABLE = "REVIEW.NOT_EDITABLE";
    public const string INVALID_STATUS_TRANSITION = "REVIEW.INVALID_STATUS_TRANSITION";
    public const string REVIEW_NOT_RESPONDABLE = "REVIEW.NOT_RESPONDABLE";
    public const string INVALID_RESPONSE_CONTENT = "REVIEW.INVALID_RESPONSE_CONTENT";
}

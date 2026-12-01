namespace ReviewNotificationModule.Application.Messages;

internal static class GetProductReviewsMessages
{
    public const string Retrieved = "Product reviews retrieved successfully.";
    public const string InvalidProductId = "The product ID is invalid.";
    public const string InvalidPagination = "The pagination parameters are invalid.";
    public const string UnknownReviewer = "Customer";
    public const string UnknownResponder = "Staff member";
}

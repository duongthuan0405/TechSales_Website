namespace ReviewNotificationModule.Application.Messages;

internal static class UpdateMyReviewMessages
{
    public const string InvalidReviewId = "The review ID is invalid.";
    public const string NotFound = "The review was not found.";
    public const string Changed = "The review changed before it could be updated.";
    public const string Updated = "Review updated successfully.";
}

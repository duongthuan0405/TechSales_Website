namespace ReviewNotificationModule.Application.Messages;

internal static class HideReviewMessages
{
    public const string InvalidReviewId = "The review ID is invalid.";
    public const string NotFound = "The review was not found.";
    public const string InvalidStatus = "The review cannot be hidden in its current status.";
    public const string Changed = "The review changed before it could be hidden.";
    public const string Hidden = "The review is hidden.";
}

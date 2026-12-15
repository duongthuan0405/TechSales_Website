namespace ReviewNotificationModule.Application.Messages;

internal static class DeleteReviewMessages
{
    public const string InvalidStatus = "The review cannot be deleted in its current status.";
    public const string Changed = "The review changed before it could be deleted.";
    public const string Deleted = "The review is deleted.";
}

namespace ReviewNotificationModule.Application.Messages;

internal static class GetReviewsForManagementMessages
{
    public const string Retrieved = "Reviews retrieved for management.";
    public const string InvalidStatus = "The status filter must be VISIBLE, HIDDEN, or DELETED.";
}

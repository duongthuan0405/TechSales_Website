namespace ReviewNotificationModule.Application.Messages;

internal static class ShowReviewMessages
{
    public const string InvalidStatus = "The review cannot be shown in its current status.";
    public const string Changed = "The review changed before it could be shown.";
    public const string Shown = "The review is visible.";
}

using ReviewNotificationModule.Domain.Constants;

namespace ReviewNotificationModule.Domain.Exceptions;

internal static class DomainExceptionMessage
{
    public static string InvalidId(string fieldName) => $"The {fieldName} identifier is invalid.";

    public static readonly string InvalidRating =
        $"The rating must be between {ReviewConstants.MinRating} and {ReviewConstants.MaxRating} stars.";
    public static readonly string InvalidComment =
        $"The comment must contain at most {ReviewConstants.MaxCommentLength} characters and cannot contain NUL characters.";
    public const string NotReviewOwner = "You can only edit your own review.";
    public const string ReviewNotEditable = "Only visible reviews can be edited.";
    public const string InvalidStatusTransition = "The current review status does not allow this action.";
    public const string ReviewNotRespondable = "A response cannot be added to a review in its current status.";
    public static readonly string InvalidResponseContent =
        $"The response must contain text, have at most {ReviewConstants.MaxResponseLength} characters, and contain no NUL characters.";
}

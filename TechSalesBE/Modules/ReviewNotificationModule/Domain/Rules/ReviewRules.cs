using CommonModule.Domain.Exceptions;
using ReviewNotificationModule.Domain.Constants;
using ReviewNotificationModule.Domain.Enums;
using ReviewNotificationModule.Domain.Exceptions;

namespace ReviewNotificationModule.Domain.Rules;

internal static class ReviewRules
{
    public const ReviewStatus PublicStatus = ReviewStatus.VISIBLE;

    public static bool IsManagementStatusFilter(string? status) =>
        status == null || Enum.GetNames<ReviewStatus>().Contains(status, StringComparer.OrdinalIgnoreCase);

    public static bool IsValidId(Guid id) => id != Guid.Empty;

    public static bool IsValidRating(int rating) =>
        rating >= ReviewConstants.MinRating && rating <= ReviewConstants.MaxRating;

    public static bool IsValidComment(string? comment) =>
        comment == null || IsValidText(comment, ReviewConstants.MaxCommentLength);

    public static bool IsValidResponseContent(string? content) =>
        !string.IsNullOrWhiteSpace(content) && IsValidText(content, ReviewConstants.MaxResponseLength);

    public static void EnsureValidId(Guid id, string fieldName)
    {
        if (!IsValidId(id))
        {
            throw new DomainException(DomainExceptionCode.INVALID_ID, DomainExceptionMessage.InvalidId(fieldName));
        }
    }

    public static void EnsureValidReviewDetails(int rating, string? comment)
    {
        if (!IsValidRating(rating))
        {
            throw new DomainException(DomainExceptionCode.INVALID_RATING, DomainExceptionMessage.InvalidRating);
        }

        if (!IsValidComment(comment))
        {
            throw new DomainException(DomainExceptionCode.INVALID_COMMENT, DomainExceptionMessage.InvalidComment);
        }
    }

    public static void EnsureCanEdit(Guid ownerId, Guid actorId, ReviewStatus? status)
    {
        if (ownerId != actorId)
        {
            throw new DomainException(DomainExceptionCode.NOT_REVIEW_OWNER, DomainExceptionMessage.NotReviewOwner);
        }

        if (status != ReviewStatus.VISIBLE)
        {
            throw new DomainException(DomainExceptionCode.REVIEW_NOT_EDITABLE, DomainExceptionMessage.ReviewNotEditable);
        }
    }

    public static bool ShouldChangeStatus(ReviewStatus? currentStatus, ReviewStatus targetStatus)
    {
        if ((currentStatus, targetStatus) is
            (ReviewStatus.VISIBLE, ReviewStatus.VISIBLE)
            or (ReviewStatus.HIDDEN, ReviewStatus.HIDDEN)
            or (ReviewStatus.DELETED, ReviewStatus.DELETED))
        {
            return false;
        }

        if ((currentStatus, targetStatus) is
            (ReviewStatus.VISIBLE, ReviewStatus.HIDDEN or ReviewStatus.DELETED)
            or (ReviewStatus.HIDDEN, ReviewStatus.VISIBLE or ReviewStatus.DELETED))
        {
            return true;
        }

        throw new DomainException(DomainExceptionCode.INVALID_STATUS_TRANSITION, DomainExceptionMessage.InvalidStatusTransition);
    }

    public static void EnsureCanRespond(ReviewStatus? status)
    {
        if (status != ReviewStatus.VISIBLE && status != ReviewStatus.HIDDEN)
        {
            throw new DomainException(DomainExceptionCode.REVIEW_NOT_RESPONDABLE, DomainExceptionMessage.ReviewNotRespondable);
        }
    }

    public static void EnsureValidResponseContent(string content)
    {
        if (!IsValidResponseContent(content))
        {
            throw new DomainException(DomainExceptionCode.INVALID_RESPONSE_CONTENT, DomainExceptionMessage.InvalidResponseContent);
        }
    }

    private static bool IsValidText(string text, int maxLength) =>
        !text.Contains('\0') && text.EnumerateRunes().Count() <= maxLength;
}

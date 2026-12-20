using CommonModule.BusinessExceptions;
using CommonModule.Domain.Exceptions;
using ReviewNotificationModule.Application.Messages;
using ReviewNotificationModule.Application.Repositories;
using ReviewNotificationModule.Domain.Entities;
using ReviewNotificationModule.Domain.Enums;
using ReviewNotificationModule.Domain.Exceptions;

namespace ReviewNotificationModule.Application.UseCases.Reviews;

internal static class ReviewStatusChange
{
    public static async Task<(Review Review, bool Changed)> ApplyAsync(IReviewRepository reviews, Guid reviewId,
        Func<Review, DateTimeOffset, bool> changeStatus, string invalidStatusMessage, string changedMessage,
        CancellationToken cancellationToken)
    {
        Review? review = await reviews.FindAsync(reviewId, cancellationToken);
        if (review == null)
        {
            throw new BusinessException(BusinessExceptionCode.NOT_FOUND, ReviewStatusMessages.NotFound);
        }

        ReviewStatus? previousStatus = review.Status;
        bool changed;
        try
        {
            changed = changeStatus(review, DateTimeOffset.UtcNow);
        }
        catch (DomainException exception) when (exception.Code == DomainExceptionCode.INVALID_STATUS_TRANSITION)
        {
            throw new BusinessException(BusinessExceptionCode.CONFLICT, invalidStatusMessage);
        }

        if (changed && !await reviews.TryUpdateStatusAsync(review, previousStatus, cancellationToken))
        {
            Review? current = await reviews.FindAsync(reviewId, cancellationToken);
            if (current == null || current.Status != review.Status)
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, changedMessage);
            }

            review = current;
            changed = false;
        }

        return (review, changed);
    }
}

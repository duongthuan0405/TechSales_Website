using CommonModule.BusinessExceptions;
using CommonModule.Domain.Exceptions;
using MediatR;
using ReviewNotificationModule.Application.Messages;
using ReviewNotificationModule.Application.Repositories;
using ReviewNotificationModule.Domain.Entities;
using ReviewNotificationModule.Domain.Enums;
using ReviewNotificationModule.Domain.Exceptions;

namespace ReviewNotificationModule.Application.UseCases.Reviews.HideReview;

internal sealed class HideReview_UCHandler : IRequestHandler<HideReview_UCInput, HideReview_UCOutput>
{
    private readonly IReviewRepository _reviews;

    public HideReview_UCHandler(IReviewRepository reviews)
    {
        _reviews = reviews;
    }

    public async Task<HideReview_UCOutput> Handle(HideReview_UCInput input, CancellationToken cancellationToken)
    {
        Review? review = await _reviews.FindAsync(input.ReviewId, cancellationToken);
        if (review == null)
        {
            throw new BusinessException(BusinessExceptionCode.NOT_FOUND, HideReviewMessages.NotFound);
        }

        ReviewStatus? previousStatus = review.Status;
        bool changed;
        try
        {
            changed = review.Hide(DateTimeOffset.UtcNow);
        }
        catch (DomainException exception) when (exception.Code == DomainExceptionCode.INVALID_STATUS_TRANSITION)
        {
            throw new BusinessException(BusinessExceptionCode.CONFLICT, HideReviewMessages.InvalidStatus);
        }

        if (changed && !await _reviews.TryUpdateStatusAsync(review, previousStatus, cancellationToken))
        {
            Review? current = await _reviews.FindAsync(input.ReviewId, cancellationToken);
            if (current == null || current.Status != review.Status)
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, HideReviewMessages.Changed);
            }

            review = current;
        }

        return new HideReview_UCOutput(review.Id, review.Status!.Value.ToString(), review.UpdatedAt);
    }
}

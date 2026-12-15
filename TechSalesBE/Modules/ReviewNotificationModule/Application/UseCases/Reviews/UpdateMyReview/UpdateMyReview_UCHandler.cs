using CommonModule.BusinessExceptions;
using CommonModule.Domain.Exceptions;
using MediatR;
using ReviewNotificationModule.Application.Messages;
using ReviewNotificationModule.Application.Repositories;
using ReviewNotificationModule.Domain.Entities;
using ReviewNotificationModule.Domain.Exceptions;

namespace ReviewNotificationModule.Application.UseCases.Reviews.UpdateMyReview;

internal sealed class UpdateMyReview_UCHandler : IRequestHandler<UpdateMyReview_UCInput, UpdateMyReview_UCOutput>
{
    private readonly IReviewRepository _reviews;

    public UpdateMyReview_UCHandler(IReviewRepository reviews)
    {
        _reviews = reviews;
    }

    public async Task<UpdateMyReview_UCOutput> Handle(UpdateMyReview_UCInput input, CancellationToken cancellationToken)
    {
        Review? review = await _reviews.FindAsync(input.ReviewId, cancellationToken);
        if (review == null)
        {
            throw new BusinessException(BusinessExceptionCode.NOT_FOUND, UpdateMyReviewMessages.NotFound);
        }

        try
        {
            review.UpdateContent(input.UserId, input.Rating, input.Comment, DateTimeOffset.UtcNow);
        }
        catch (DomainException exception) when (exception.Code == DomainExceptionCode.NOT_REVIEW_OWNER)
        {
            throw new BusinessException(BusinessExceptionCode.FORBIDDEN, exception.Message);
        }
        catch (DomainException exception) when (exception.Code == DomainExceptionCode.REVIEW_NOT_EDITABLE)
        {
            throw new BusinessException(BusinessExceptionCode.CONFLICT, exception.Message);
        }

        if (!await _reviews.TryUpdateVisibleContentAsync(review, cancellationToken))
        {
            throw new BusinessException(BusinessExceptionCode.CONFLICT, UpdateMyReviewMessages.Changed);
        }

        return new UpdateMyReview_UCOutput(review.Id, review.UserId, review.ProductId, review.Rating, review.Comment,
            review.Status!.Value.ToString(), review.CreatedAt, review.UpdatedAt);
    }
}

using CommonModule.BusinessExceptions;
using MediatR;
using ReviewNotificationModule.Application.Messages;
using ReviewNotificationModule.Application.Ports;
using ReviewNotificationModule.Application.Repositories;
using ReviewNotificationModule.Domain.Entities;

namespace ReviewNotificationModule.Application.UseCases.Reviews.CreateReview;

internal sealed class CreateReview_UCHandler : IRequestHandler<CreateReview_UCInput, CreateReview_UCOutput>
{
    private readonly IReviewOrders _orders;
    private readonly IReviewRepository _reviews;

    public CreateReview_UCHandler(IReviewOrders orders, IReviewRepository reviews)
    {
        _orders = orders;
        _reviews = reviews;
    }

    public async Task<CreateReview_UCOutput> Handle(CreateReview_UCInput input, CancellationToken cancellationToken)
    {
        if (await _reviews.ExistsAsync(input.UserId, input.ProductId, cancellationToken))
        {
            throw AlreadyReviewed();
        }

        if (!await _orders.HasDeliveredProductAsync(input.UserId, input.ProductId, cancellationToken))
        {
            throw new BusinessException(BusinessExceptionCode.FORBIDDEN, CreateReviewMessages.PurchaseRequired);
        }

        Review review = Review.Create(input.UserId, input.ProductId, input.Rating, input.Comment, DateTimeOffset.UtcNow);
        if (!await _reviews.TryAddAsync(review, cancellationToken))
        {
            throw AlreadyReviewed();
        }

        return new CreateReview_UCOutput(review.Id, review.UserId, review.ProductId, review.Rating,
            review.Comment, review.Status!.Value.ToString(), review.CreatedAt!.Value, review.UpdatedAt);
    }

    private static BusinessException AlreadyReviewed() =>
        new BusinessException(BusinessExceptionCode.CONFLICT, CreateReviewMessages.AlreadyReviewed);
}

using MediatR;
using ReviewNotificationModule.Application.Messages;
using ReviewNotificationModule.Application.Repositories;
using ReviewNotificationModule.Domain.Entities;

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
        (Review review, bool changed) = await ReviewStatusChange.ApplyAsync(_reviews, input.ReviewId,
            static (review, now) => review.Hide(now), HideReviewMessages.InvalidStatus, HideReviewMessages.Changed,
            cancellationToken);
        return new HideReview_UCOutput(review.Id, review.Status!.Value.ToString(), review.UpdatedAt, changed);
    }
}

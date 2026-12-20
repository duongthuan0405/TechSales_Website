using MediatR;
using ReviewNotificationModule.Application.Messages;
using ReviewNotificationModule.Application.Repositories;
using ReviewNotificationModule.Domain.Entities;

namespace ReviewNotificationModule.Application.UseCases.Reviews.ShowReview;

internal sealed class ShowReview_UCHandler : IRequestHandler<ShowReview_UCInput, ShowReview_UCOutput>
{
    private readonly IReviewRepository _reviews;

    public ShowReview_UCHandler(IReviewRepository reviews)
    {
        _reviews = reviews;
    }

    public async Task<ShowReview_UCOutput> Handle(ShowReview_UCInput input, CancellationToken cancellationToken)
    {
        (Review review, bool changed) = await ReviewStatusChange.ApplyAsync(_reviews, input.ReviewId,
            static (review, now) => review.Show(now), ShowReviewMessages.InvalidStatus, ShowReviewMessages.Changed,
            cancellationToken);
        return new ShowReview_UCOutput(review.Id, review.Status!.Value.ToString(), review.UpdatedAt, changed);
    }
}

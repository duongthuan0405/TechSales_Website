using MediatR;
using ReviewNotificationModule.Application.Messages;
using ReviewNotificationModule.Application.Repositories;
using ReviewNotificationModule.Domain.Entities;

namespace ReviewNotificationModule.Application.UseCases.Reviews.DeleteReview;

internal sealed class DeleteReview_UCHandler : IRequestHandler<DeleteReview_UCInput, DeleteReview_UCOutput>
{
    private readonly IReviewRepository _reviews;

    public DeleteReview_UCHandler(IReviewRepository reviews)
    {
        _reviews = reviews;
    }

    public async Task<DeleteReview_UCOutput> Handle(DeleteReview_UCInput input, CancellationToken cancellationToken)
    {
        (Review review, bool changed) = await ReviewStatusChange.ApplyAsync(_reviews, input.ReviewId,
            static (review, now) => review.Delete(now), DeleteReviewMessages.InvalidStatus, DeleteReviewMessages.Changed,
            cancellationToken);
        return new DeleteReview_UCOutput(review.Id, review.Status!.Value.ToString(), review.UpdatedAt, changed);
    }
}

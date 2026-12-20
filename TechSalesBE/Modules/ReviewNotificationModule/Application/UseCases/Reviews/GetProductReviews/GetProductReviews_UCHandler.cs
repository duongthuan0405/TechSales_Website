using MediatR;
using ReviewNotificationModule.Application.Messages;
using ReviewNotificationModule.Application.Ports;
using ReviewNotificationModule.Application.Repositories;
using ReviewNotificationModule.Domain.Entities;

namespace ReviewNotificationModule.Application.UseCases.Reviews.GetProductReviews;

internal sealed class GetProductReviews_UCHandler : IRequestHandler<GetProductReviews_UCInput, GetProductReviews_UCOutput>
{
    private readonly IReviewRepository _reviews;
    private readonly IReviewUsers _users;

    public GetProductReviews_UCHandler(IReviewRepository reviews, IReviewUsers users)
    {
        _reviews = reviews;
        _users = users;
    }

    public async Task<GetProductReviews_UCOutput> Handle(GetProductReviews_UCInput input, CancellationToken cancellationToken)
    {
        ProductReviewPage page = await _reviews.GetPublicPageAsync(input.ProductId, input.ViewerId, input.PageNumber,
            input.PageSize, cancellationToken);
        Dictionary<Guid, ReviewUserProfile> profiles = await ReviewPageProfiles.LoadAsync(page.Items, _users, cancellationToken);
        List<GetProductReviews_UCOutput.Item> items = page.Items.Select(item => MapItem(item, profiles, input.ViewerId)).ToList();

        return new GetProductReviews_UCOutput(items, page.TotalCount, input.PageNumber, input.PageSize, page.AverageRating);
    }

    private static GetProductReviews_UCOutput.Item MapItem(ProductReviewPage.Item item,
        Dictionary<Guid, ReviewUserProfile> profilesById, Guid? viewerId)
    {
        Review review = item.Review;
        ReviewUserProfile? reviewer = profilesById.GetValueOrDefault(review.UserId);
        var author = new GetProductReviews_UCOutput.AuthorProfile(
            reviewer?.FullName ?? ReviewListMessages.UnknownReviewer, reviewer?.AvatarUrl);
        List<GetProductReviews_UCOutput.Response> responses = new List<GetProductReviews_UCOutput.Response>(item.Responses.Count);
        foreach (ReviewResponse response in item.Responses)
        {
            ReviewUserProfile? responder = profilesById.GetValueOrDefault(response.UserId);
            responses.Add(new GetProductReviews_UCOutput.Response(response.Id, response.ReviewId, response.UserId,
                responder?.FullName ?? ReviewListMessages.UnknownResponder, responder?.AvatarUrl,
                response.Content, response.CreatedAt));
        }

        return new GetProductReviews_UCOutput.Item(review.Id, review.Rating, review.Comment, review.CreatedAt,
            review.UpdatedAt, author, responses, viewerId.HasValue && review.UserId == viewerId.Value);
    }
}

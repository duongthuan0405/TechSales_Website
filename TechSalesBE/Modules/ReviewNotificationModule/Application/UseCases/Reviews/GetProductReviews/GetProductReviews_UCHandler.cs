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
        List<GetProductReviews_UCOutput.Item> items = new List<GetProductReviews_UCOutput.Item>(page.Items.Count);
        if (page.Items.Count > 0)
        {
            List<Guid> userIds = page.Items.Select(item => item.Review.UserId)
                .Concat(page.Items.SelectMany(item => item.Responses.Select(response => response.UserId)))
                .Distinct()
                .ToList();
            List<ReviewUserProfile> profiles = await _users.GetProfilesAsync(userIds, cancellationToken);
            Dictionary<Guid, ReviewUserProfile> profilesById = profiles.ToDictionary(profile => profile.UserId);
            items.AddRange(page.Items.Select(item => MapItem(item, profilesById)));
        }

        return new GetProductReviews_UCOutput(items, page.TotalCount, input.PageNumber, input.PageSize, page.AverageRating);
    }

    private static GetProductReviews_UCOutput.Item MapItem(ProductReviewPage.Item item,
        Dictionary<Guid, ReviewUserProfile> profilesById)
    {
        Review review = item.Review;
        ReviewUserProfile? reviewer = profilesById.GetValueOrDefault(review.UserId);
        var author = new GetProductReviews_UCOutput.AuthorProfile(
            reviewer?.FullName ?? GetProductReviewsMessages.UnknownReviewer, reviewer?.AvatarUrl);
        List<GetProductReviews_UCOutput.Response> responses = new List<GetProductReviews_UCOutput.Response>(item.Responses.Count);
        foreach (ReviewResponse response in item.Responses)
        {
            ReviewUserProfile? responder = profilesById.GetValueOrDefault(response.UserId);
            responses.Add(new GetProductReviews_UCOutput.Response(response.Id, response.ReviewId, response.UserId,
                responder?.FullName ?? GetProductReviewsMessages.UnknownResponder, responder?.AvatarUrl,
                response.Content, response.CreatedAt));
        }

        return new GetProductReviews_UCOutput.Item(review.Id, review.Rating, review.Comment, review.CreatedAt,
            review.UpdatedAt, author, responses);
    }
}

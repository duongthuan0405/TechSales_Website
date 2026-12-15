using MediatR;
using ReviewNotificationModule.Application.Messages;
using ReviewNotificationModule.Application.Ports;
using ReviewNotificationModule.Application.Repositories;
using ReviewNotificationModule.Domain.Entities;
using ReviewNotificationModule.Domain.Enums;

namespace ReviewNotificationModule.Application.UseCases.Reviews.GetReviewsForManagement;

internal sealed class GetReviewsForManagement_UCHandler : IRequestHandler<GetReviewsForManagement_UCInput, GetReviewsForManagement_UCOutput>
{
    private readonly IReviewRepository _reviews;
    private readonly IReviewUsers _users;

    public GetReviewsForManagement_UCHandler(IReviewRepository reviews, IReviewUsers users)
    {
        _reviews = reviews;
        _users = users;
    }

    public async Task<GetReviewsForManagement_UCOutput> Handle(GetReviewsForManagement_UCInput input, CancellationToken cancellationToken)
    {
        ReviewStatus? status = null;
        if (input.Status != null)
        {
            status = Enum.Parse<ReviewStatus>(input.Status, ignoreCase: true);
        }

        (List<ProductReviewPage.Item> rows, int totalCount) = await _reviews.GetManagementPageAsync(
            input.ProductId, status, input.Rating, input.PageNumber, input.PageSize, cancellationToken);
        Dictionary<Guid, ReviewUserProfile> profiles = await ReviewPageProfiles.LoadAsync(rows, _users, cancellationToken);
        List<GetReviewsForManagement_UCOutput.Item> items = rows.Select(row => MapItem(row, profiles)).ToList();

        return new GetReviewsForManagement_UCOutput(items, totalCount, input.PageNumber, input.PageSize);
    }

    private static GetReviewsForManagement_UCOutput.Item MapItem(ProductReviewPage.Item row,
        Dictionary<Guid, ReviewUserProfile> profiles)
    {
        Review review = row.Review;
        ReviewUserProfile? reviewer = profiles.GetValueOrDefault(review.UserId);
        List<GetReviewsForManagement_UCOutput.Response> responses = new List<GetReviewsForManagement_UCOutput.Response>(row.Responses.Count);
        foreach (ReviewResponse response in row.Responses)
        {
            ReviewUserProfile? responder = profiles.GetValueOrDefault(response.UserId);
            responses.Add(new GetReviewsForManagement_UCOutput.Response(response.Id, response.ReviewId, response.UserId,
                responder?.FullName ?? ReviewListMessages.UnknownResponder, responder?.AvatarUrl, response.Content,
                response.CreatedAt, response.UpdatedAt));
        }

        return new GetReviewsForManagement_UCOutput.Item(review.Id, review.ProductId, review.UserId,
            reviewer?.FullName ?? ReviewListMessages.UnknownReviewer, reviewer?.AvatarUrl, review.Rating, review.Comment,
            review.Status?.ToString(), review.CreatedAt, review.UpdatedAt, responses);
    }
}

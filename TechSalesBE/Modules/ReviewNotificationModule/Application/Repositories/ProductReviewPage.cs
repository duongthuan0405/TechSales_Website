using ReviewNotificationModule.Domain.Entities;

namespace ReviewNotificationModule.Application.Repositories;

internal sealed record ProductReviewPage(List<ProductReviewPage.Item> Items, int TotalCount, decimal AverageRating)
{
    internal sealed record Item(Review Review, List<ReviewResponse> Responses);
}

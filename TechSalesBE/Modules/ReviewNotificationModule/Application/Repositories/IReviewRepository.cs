using ReviewNotificationModule.Domain.Entities;
using ReviewNotificationModule.Domain.Enums;

namespace ReviewNotificationModule.Application.Repositories;

internal interface IReviewRepository
{
    Task<bool> ExistsAsync(Guid userId, Guid productId, CancellationToken cancellationToken);

    Task<bool> TryAddAsync(Review review, CancellationToken cancellationToken);

    Task<Review?> FindAsync(Guid reviewId, CancellationToken cancellationToken);

    Task<Review?> FindForResponseAsync(Guid reviewId, CancellationToken cancellationToken);

    void AddResponse(ReviewResponse response);

    Task<bool> TryUpdateVisibleContentAsync(Review review, CancellationToken cancellationToken);

    Task<bool> TryUpdateStatusAsync(Review review, ReviewStatus? expectedStatus, CancellationToken cancellationToken);

    Task<ProductReviewPage> GetPublicPageAsync(Guid productId, Guid? viewerId, int pageNumber, int pageSize,
        CancellationToken cancellationToken);

    Task<(List<ProductReviewPage.Item> Items, int TotalCount)> GetManagementPageAsync(Guid? productId,
        ReviewStatus? status, int? rating, int pageNumber, int pageSize, CancellationToken cancellationToken);
}

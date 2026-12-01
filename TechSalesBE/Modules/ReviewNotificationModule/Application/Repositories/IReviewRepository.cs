using ReviewNotificationModule.Domain.Entities;

namespace ReviewNotificationModule.Application.Repositories;

internal interface IReviewRepository
{
    Task<bool> ExistsAsync(Guid userId, Guid productId, CancellationToken cancellationToken);

    Task<bool> TryAddAsync(Review review, CancellationToken cancellationToken);

    Task<ProductReviewPage> GetPublicPageAsync(Guid productId, Guid? viewerId, int pageNumber, int pageSize,
        CancellationToken cancellationToken);
}

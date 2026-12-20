using Microsoft.EntityFrameworkCore;
using ReviewNotificationModule.Contracts;
using ReviewNotificationModule.Infrastructure.Persistence;

namespace ReviewNotificationModule.Infrastructure.Services;

internal sealed class ReviewNotificationRecipientQuery : IReviewNotificationRecipient
{
    private readonly ReviewNotificationDbContext _db;

    public ReviewNotificationRecipientQuery(ReviewNotificationDbContext db)
    {
        _db = db;
    }

    public Task<ReviewNotificationRecipient?> GetAsync(Guid reviewId, CancellationToken cancellationToken = default)
    {
        return _db.Reviews.AsNoTracking().Where(review => review.Id == reviewId)
            .Select(review => new ReviewNotificationRecipient(review.UserId, review.ProductId))
            .SingleOrDefaultAsync(cancellationToken);
    }
}

using Microsoft.EntityFrameworkCore;
using Npgsql;
using ReviewNotificationModule.Application.Repositories;
using ReviewNotificationModule.Domain.Entities;
using ReviewNotificationModule.Infrastructure.Persistence;
using ReviewNotificationModule.Infrastructure.Persistence.Configurations;
using ReviewNotificationModule.Infrastructure.Persistence.Models;

namespace ReviewNotificationModule.Infrastructure.Repositories;

internal sealed class ReviewRepository : IReviewRepository
{
    private readonly ReviewNotificationDbContext _db;

    public ReviewRepository(ReviewNotificationDbContext db)
    {
        _db = db;
    }

    public Task<bool> ExistsAsync(Guid userId, Guid productId, CancellationToken cancellationToken)
    {
        return _db.Reviews.AnyAsync(review => review.UserId == userId && review.ProductId == productId, cancellationToken);
    }

    public async Task<bool> TryAddAsync(Review review, CancellationToken cancellationToken)
    {
        ReviewDbModel row = new ReviewDbModel
        {
            Id = review.Id,
            UserId = review.UserId,
            ProductId = review.ProductId,
            Rating = review.Rating,
            Comment = review.Comment,
            Status = review.Status,
            CreatedAt = review.CreatedAt,
            UpdatedAt = review.UpdatedAt
        };

        _db.Reviews.Add(row);
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            SchemaName: ReviewNotificationDbContext.Schema,
            TableName: "Review",
            ConstraintName: ReviewConfiguration.UserProductIndex
        })
        {
            _db.Entry(row).State = EntityState.Detached;
            return false;
        }
    }
}

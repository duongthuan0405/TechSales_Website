using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using ReviewNotificationModule.Application.Repositories;
using ReviewNotificationModule.Domain.Entities;
using ReviewNotificationModule.Domain.Rules;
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

    public async Task<Review?> FindAsync(Guid reviewId, CancellationToken cancellationToken)
    {
        ReviewDbModel? row = await _db.Reviews.AsNoTracking()
            .SingleOrDefaultAsync(review => review.Id == reviewId, cancellationToken);
        if (row == null)
        {
            return null;
        }

        return RestoreReview(row);
    }

    public async Task<bool> TryUpdateVisibleContentAsync(Review review, CancellationToken cancellationToken)
    {
        int affected = await _db.Reviews
            .Where(row => row.Id == review.Id && row.UserId == review.UserId && row.Status == ReviewRules.PublicStatus)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(row => row.Rating, review.Rating)
                .SetProperty(row => row.Comment, review.Comment)
                .SetProperty(row => row.UpdatedAt, review.UpdatedAt), cancellationToken);
        return affected == 1;
    }

    public async Task<ProductReviewPage> GetPublicPageAsync(Guid productId, Guid? viewerId, int pageNumber,
        int pageSize, CancellationToken cancellationToken)
    {
        // Keep the count, average, and page on the same snapshot during concurrent moderation.
        await using IDbContextTransaction transaction =
            await _db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        IQueryable<ReviewDbModel> visibleReviews = _db.Reviews.AsNoTracking()
            .Where(review => review.ProductId == productId && review.Status == ReviewRules.PublicStatus);
        var statistics = await visibleReviews.GroupBy(review => review.ProductId)
            .Select(group => new
            {
                TotalCount = group.Count(),
                AverageRating = group.Average(review => (decimal)review.Rating)
            })
            .SingleOrDefaultAsync(cancellationToken);
        List<ReviewDbModel> rows = await visibleReviews
            .OrderByDescending(review => review.UserId == viewerId)
            .ThenByDescending(review => review.CreatedAt.HasValue)
            .ThenByDescending(review => review.CreatedAt)
            .ThenBy(review => review.Id)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Include(review => review.Responses)
            .ToListAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        List<ProductReviewPage.Item> items = rows.Select(MapPublicReview).ToList();
        return new ProductReviewPage(items, statistics?.TotalCount ?? 0, statistics?.AverageRating ?? 0m);
    }

    private static ProductReviewPage.Item MapPublicReview(ReviewDbModel row)
    {
        Review review = RestoreReview(row);
        List<ReviewResponse> responses = row.Responses
            .OrderByDescending(response => response.CreatedAt.HasValue)
            .ThenBy(response => response.CreatedAt)
            .ThenBy(response => response.Id)
            .Select(response => ReviewResponse.Restore(response.Id, response.ReviewId, response.UserId, response.Content,
                response.CreatedAt, response.UpdatedAt))
            .ToList();
        return new ProductReviewPage.Item(review, responses);
    }
    private static Review RestoreReview(ReviewDbModel row) =>
        Review.Restore(row.Id, row.UserId, row.ProductId, row.Rating, row.Comment, row.Status, row.CreatedAt, row.UpdatedAt);
}

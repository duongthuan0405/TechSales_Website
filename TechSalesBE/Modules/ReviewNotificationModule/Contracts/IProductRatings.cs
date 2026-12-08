namespace ReviewNotificationModule.Contracts;

public interface IProductRatings
{
    /// <summary>
    /// Returns the count and unrounded average of visible reviews, grouped by product.
    /// Products without visible reviews have no snapshot.
    /// </summary>
    Task<List<ProductRatingSnapshot>> GetRatingsAsync(CancellationToken cancellationToken);
}

public sealed record ProductRatingSnapshot(Guid ProductId, double AverageRating, int ReviewCount);

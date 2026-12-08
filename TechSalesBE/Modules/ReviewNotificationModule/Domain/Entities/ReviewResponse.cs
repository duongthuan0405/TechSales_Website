using ReviewNotificationModule.Domain.Rules;

namespace ReviewNotificationModule.Domain.Entities;

internal sealed class ReviewResponse
{
    public Guid Id { get; }
    public Guid ReviewId { get; }
    public Guid UserId { get; }
    public string? Content { get; }
    public DateTimeOffset? CreatedAt { get; }
    public DateTimeOffset? UpdatedAt { get; }

    private ReviewResponse(Guid id, Guid reviewId, Guid userId, string? content,
        DateTimeOffset? createdAt, DateTimeOffset? updatedAt)
    {
        Id = id;
        ReviewId = reviewId;
        UserId = userId;
        Content = content;
        CreatedAt = createdAt;
        UpdatedAt = updatedAt;
    }

    internal static ReviewResponse Create(Guid reviewId, Guid userId, string content, DateTimeOffset now)
    {
        ReviewRules.EnsureValidId(reviewId, nameof(ReviewId));
        ReviewRules.EnsureValidId(userId, nameof(UserId));
        ReviewRules.EnsureValidResponseContent(content);

        return new ReviewResponse(Guid.NewGuid(), reviewId, userId, content, now.ToUniversalTime(), updatedAt: null);
    }

    public static ReviewResponse Restore(Guid id, Guid reviewId, Guid userId, string? content,
        DateTimeOffset? createdAt, DateTimeOffset? updatedAt)
    {
        return new ReviewResponse(id, reviewId, userId, content, createdAt, updatedAt);
    }
}

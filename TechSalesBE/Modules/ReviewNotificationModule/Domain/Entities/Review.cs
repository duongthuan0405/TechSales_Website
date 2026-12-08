using ReviewNotificationModule.Domain.Enums;
using ReviewNotificationModule.Domain.Rules;

namespace ReviewNotificationModule.Domain.Entities;

internal sealed class Review
{
    public Guid Id { get; }
    public Guid UserId { get; }
    public Guid ProductId { get; }
    public int Rating { get; private set; }
    public string? Comment { get; private set; }
    public ReviewStatus? Status { get; private set; }
    public DateTimeOffset? CreatedAt { get; }
    public DateTimeOffset? UpdatedAt { get; private set; }

    private Review(Guid id, Guid userId, Guid productId, int rating, string? comment,
        ReviewStatus? status, DateTimeOffset? createdAt, DateTimeOffset? updatedAt)
    {
        Id = id;
        UserId = userId;
        ProductId = productId;
        Rating = rating;
        Comment = comment;
        Status = status;
        CreatedAt = createdAt;
        UpdatedAt = updatedAt;
    }

    public static Review Create(Guid userId, Guid productId, int rating, string? comment, DateTimeOffset now)
    {
        ReviewRules.EnsureValidId(userId, nameof(UserId));
        ReviewRules.EnsureValidId(productId, nameof(ProductId));
        ReviewRules.EnsureValidReviewDetails(rating, comment);

        return new Review(Guid.NewGuid(), userId, productId, rating, comment,
            ReviewStatus.VISIBLE, now.ToUniversalTime(), updatedAt: null);
    }

    public static Review Restore(Guid id, Guid userId, Guid productId, int rating, string? comment,
        ReviewStatus? status, DateTimeOffset? createdAt, DateTimeOffset? updatedAt)
    {
        return new Review(id, userId, productId, rating, comment, status, createdAt, updatedAt);
    }

    public void UpdateContent(Guid actorId, int rating, string? comment, DateTimeOffset now)
    {
        ReviewRules.EnsureValidId(actorId, nameof(UserId));
        ReviewRules.EnsureCanEdit(UserId, actorId, Status);
        ReviewRules.EnsureValidReviewDetails(rating, comment);

        Rating = rating;
        Comment = comment;
        UpdatedAt = now.ToUniversalTime();
    }

    public bool Hide(DateTimeOffset now) => ChangeStatus(ReviewStatus.HIDDEN, now);

    public bool Show(DateTimeOffset now) => ChangeStatus(ReviewStatus.VISIBLE, now);

    public bool Delete(DateTimeOffset now) => ChangeStatus(ReviewStatus.DELETED, now);

    public ReviewResponse CreateResponse(Guid userId, string content, DateTimeOffset now)
    {
        ReviewRules.EnsureCanRespond(Status);
        return ReviewResponse.Create(Id, userId, content, now);
    }

    private bool ChangeStatus(ReviewStatus targetStatus, DateTimeOffset now)
    {
        if (!ReviewRules.ShouldChangeStatus(Status, targetStatus))
        {
            return false;
        }

        Status = targetStatus;
        UpdatedAt = now.ToUniversalTime();
        return true;
    }
}

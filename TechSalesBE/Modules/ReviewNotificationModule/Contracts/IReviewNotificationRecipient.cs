namespace ReviewNotificationModule.Contracts;

public interface IReviewNotificationRecipient
{
    Task<ReviewNotificationRecipient?> GetAsync(Guid reviewId, CancellationToken cancellationToken = default);
}

public sealed record ReviewNotificationRecipient(Guid UserId, Guid ProductId);

namespace ReviewNotificationModule.Application.UseCases.Reviews.CreateReviewResponse;

internal sealed record CreateReviewResponse_UCOutput(Guid Id, Guid ReviewId, Guid UserId, string? Content,
    DateTimeOffset? CreatedAt, DateTimeOffset? UpdatedAt);

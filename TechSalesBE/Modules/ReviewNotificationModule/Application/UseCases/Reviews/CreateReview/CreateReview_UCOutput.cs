namespace ReviewNotificationModule.Application.UseCases.Reviews.CreateReview;

internal sealed record CreateReview_UCOutput(Guid Id, Guid UserId, Guid ProductId, int Rating, string? Comment,
    string Status, DateTimeOffset CreatedAt, DateTimeOffset? UpdatedAt);

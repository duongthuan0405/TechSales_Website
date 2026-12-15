namespace ReviewNotificationModule.Application.UseCases.Reviews.UpdateMyReview;

internal sealed record UpdateMyReview_UCOutput(Guid Id, Guid UserId, Guid ProductId, int Rating, string? Comment,
    string Status, DateTimeOffset? CreatedAt, DateTimeOffset? UpdatedAt);

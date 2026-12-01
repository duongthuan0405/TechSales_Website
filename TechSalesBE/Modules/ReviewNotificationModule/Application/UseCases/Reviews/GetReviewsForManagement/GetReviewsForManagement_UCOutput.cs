namespace ReviewNotificationModule.Application.UseCases.Reviews.GetReviewsForManagement;

internal sealed record GetReviewsForManagement_UCOutput(List<GetReviewsForManagement_UCOutput.Item> Items,
    int TotalCount, int PageNumber, int PageSize)
{
    internal sealed record Item(Guid Id, Guid ProductId, Guid UserId, string UserName, string? AvatarUrl,
        int Rating, string? Comment, string? Status, DateTimeOffset? CreatedAt, DateTimeOffset? UpdatedAt,
        List<Response> Responses);

    internal sealed record Response(Guid Id, Guid ReviewId, Guid UserId, string UserName, string? AvatarUrl,
        string? Content, DateTimeOffset? CreatedAt, DateTimeOffset? UpdatedAt);
}

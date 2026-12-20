namespace ReviewNotificationModule.Application.UseCases.Reviews.GetProductReviews;

public sealed record GetProductReviews_UCOutput(List<GetProductReviews_UCOutput.Item> Items,
    int TotalCount, int PageNumber, int PageSize, decimal AverageRating)
{
    public sealed record Item(Guid Id, int Rating, string? Comment, DateTimeOffset? CreatedAt, DateTimeOffset? UpdatedAt,
        AuthorProfile Profile, List<Response> Responses, bool IsMine = false);

    public sealed record AuthorProfile(string FullName, string? AvatarUrl);

    public sealed record Response(Guid Id, Guid ReviewId, Guid UserId, string UserName, string? AvatarUrl,
        string? Content, DateTimeOffset? CreatedAt);
}

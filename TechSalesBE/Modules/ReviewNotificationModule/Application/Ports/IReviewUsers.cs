namespace ReviewNotificationModule.Application.Ports;

public interface IReviewUsers
{
    /// <summary>Returns at most one public profile per requested ID and omits missing profiles.</summary>
    Task<List<ReviewUserProfile>> GetProfilesAsync(List<Guid> userIds, CancellationToken cancellationToken);
}

public sealed record ReviewUserProfile(Guid UserId, string FullName, string? AvatarUrl);

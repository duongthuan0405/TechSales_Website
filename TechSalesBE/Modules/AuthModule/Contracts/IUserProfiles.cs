namespace AuthModule.Contracts;

public interface IUserProfiles
{
    Task<List<UserProfileSnapshot>> GetAsync(List<Guid> userIds, CancellationToken cancellationToken = default);
}

public sealed record UserProfileSnapshot(Guid UserId, string FullName, string? AvatarUrl);

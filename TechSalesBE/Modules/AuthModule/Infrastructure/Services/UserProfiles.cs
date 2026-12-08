using AuthModule.Contracts;
using AuthModule.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AuthModule.Infrastructure.Services;

internal sealed class UserProfiles : IUserProfiles
{
    private readonly AuthDbContext _db;

    public UserProfiles(AuthDbContext db)
    {
        _db = db;
    }

    public Task<List<UserProfileSnapshot>> GetAsync(List<Guid> userIds, CancellationToken cancellationToken = default)
    {
        return _db.UserProfiles.AsNoTracking().Where(profile => userIds.Contains(profile.UserId))
            .Select(profile => new UserProfileSnapshot(profile.UserId, profile.FullName, profile.AvatarUrl))
            .ToListAsync(cancellationToken);
    }
}

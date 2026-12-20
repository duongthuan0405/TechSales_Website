using AuthModule.Contracts;
using AuthModule.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AuthModule.Infrastructure.Services;

internal sealed class ActorProfiles : IActorProfiles
{
    private readonly AuthDbContext _db;

    public ActorProfiles(AuthDbContext db) => _db = db;

    public Task<List<ActorProfileSnapshot>> GetVisibleAsync(List<Guid> actorIds, Guid viewerId, bool viewerIsStaff,
        CancellationToken cancellationToken = default)
    {
        return _db.UserProfiles.AsNoTracking()
            .Where(profile => actorIds.Contains(profile.UserId) &&
                (viewerIsStaff || profile.UserId == viewerId || profile.User.UserRoles.Any(link =>
                    link.Role.Name == "Staff" || link.Role.Name == "Business Admin" ||
                    link.Role.Name == "Technical Admin")))
            .Select(profile => new ActorProfileSnapshot(profile.UserId, profile.FullName))
            .ToListAsync(cancellationToken);
    }
}

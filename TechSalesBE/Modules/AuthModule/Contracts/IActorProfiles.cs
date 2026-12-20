namespace AuthModule.Contracts;

// Safe display names for staff actions shown to authenticated users.
public interface IActorProfiles
{
    Task<List<ActorProfileSnapshot>> GetVisibleAsync(List<Guid> actorIds, Guid viewerId, bool viewerIsStaff,
        CancellationToken cancellationToken = default);
}

public sealed record ActorProfileSnapshot(Guid Id, string FullName);

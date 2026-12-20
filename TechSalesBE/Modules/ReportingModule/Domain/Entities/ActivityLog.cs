namespace ReportingModule.Domain.Entities;

internal sealed class ActivityLog
{
    public Guid Id { get; init; }
    public DateTimeOffset OccurredAt { get; init; }
    public Guid? ActorUserId { get; init; }
    public string? ActorName { get; init; }
    public string? ActorRole { get; init; }
    public string Source { get; init; } = string.Empty;
    public string Module { get; init; } = string.Empty;
    public string Action { get; init; } = string.Empty;
    public string EntityType { get; init; } = string.Empty;
    public Guid? EntityId { get; init; }
    public string Result { get; init; } = string.Empty;
    public string? ChangesJson { get; init; }
    public string? Reason { get; init; }
    public string? TraceId { get; init; }
}

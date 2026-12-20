namespace ReportingModule.Contracts;

public sealed record ActivityLogEntry(
    Guid? ActorUserId,
    string? ActorName,
    string? ActorRole,
    string Source,
    string Module,
    string Action,
    string EntityType,
    Guid? EntityId,
    string Result,
    string? ChangesJson = null,
    string? Reason = null,
    string? TraceId = null);

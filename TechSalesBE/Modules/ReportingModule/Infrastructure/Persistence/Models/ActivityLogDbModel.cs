namespace ReportingModule.Infrastructure.Persistence.Models;

internal sealed class ActivityLogDbModel
{
    public Guid Id { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public Guid? ActorUserId { get; set; }
    public string? ActorName { get; set; }
    public string? ActorRole { get; set; }
    public string Source { get; set; } = null!;
    public string Module { get; set; } = null!;
    public string Action { get; set; } = null!;
    public string EntityType { get; set; } = null!;
    public Guid? EntityId { get; set; }
    public string Result { get; set; } = null!;
    public string? Changes { get; set; }
    public string? Reason { get; set; }
    public string? TraceId { get; set; }
}

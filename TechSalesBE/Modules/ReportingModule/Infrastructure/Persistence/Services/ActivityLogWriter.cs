using System.Text.Json;
using ReportingModule.Contracts;
using ReportingModule.Infrastructure.Persistence.Models;

namespace ReportingModule.Infrastructure.Persistence.Services;

internal sealed class ActivityLogWriter : IActivityLogWriter
{
    private readonly ReportingDbContext _db;

    public ActivityLogWriter(ReportingDbContext db) => _db = db;

    public async Task<Guid> WriteAsync(ActivityLogEntry entry, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        RequireOneOf(entry.Source, nameof(entry.Source), "USER", "SYSTEM", "GATEWAY");
        RequireOneOf(entry.Result, nameof(entry.Result), "SUCCESS", "FAILED");
        RequireLength(entry.Module, nameof(entry.Module), 50);
        RequireLength(entry.Action, nameof(entry.Action), 100);
        RequireLength(entry.EntityType, nameof(entry.EntityType), 50);
        OptionalLength(entry.ActorName, nameof(entry.ActorName), 200);
        OptionalLength(entry.ActorRole, nameof(entry.ActorRole), 50);
        OptionalLength(entry.Reason, nameof(entry.Reason), 500);
        OptionalLength(entry.TraceId, nameof(entry.TraceId), 100);
        if (entry.ActorUserId == Guid.Empty || entry.EntityId == Guid.Empty)
            throw new ArgumentException("ActorUserId and EntityId must be nonempty when provided.");
        if (entry.Source == "USER" && !entry.ActorUserId.HasValue)
            throw new ArgumentException("USER activity requires ActorUserId.", nameof(entry));
        if (entry.ChangesJson is not null)
        {
            using JsonDocument document = JsonDocument.Parse(entry.ChangesJson);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                throw new ArgumentException("ChangesJson must contain a JSON object.", nameof(entry));
        }

        var log = new ActivityLogDbModel
        {
            Id = Guid.NewGuid(),
            OccurredAt = DateTimeOffset.UtcNow,
            ActorUserId = entry.ActorUserId,
            ActorName = entry.ActorName,
            ActorRole = entry.ActorRole,
            Source = entry.Source,
            Module = entry.Module.Trim().ToUpperInvariant(),
            Action = entry.Action.Trim().ToUpperInvariant(),
            EntityType = entry.EntityType.Trim(),
            EntityId = entry.EntityId,
            Result = entry.Result,
            Changes = entry.ChangesJson,
            Reason = entry.Reason,
            TraceId = entry.TraceId
        };
        _db.ActivityLogs.Add(log);
        await _db.SaveChangesAsync(cancellationToken);
        return log.Id;
    }

    private static void RequireOneOf(string value, string name, params string[] allowed)
    {
        if (!allowed.Contains(value, StringComparer.Ordinal))
            throw new ArgumentException($"{name} must be one of: {string.Join(", ", allowed)}.", name);
    }

    private static void RequireLength(string value, string name, int max)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > max)
            throw new ArgumentException($"{name} must contain 1 to {max} characters.", name);
    }

    private static void OptionalLength(string? value, string name, int max)
    {
        if (value?.Length > max)
            throw new ArgumentException($"{name} must be at most {max} characters.", name);
    }
}

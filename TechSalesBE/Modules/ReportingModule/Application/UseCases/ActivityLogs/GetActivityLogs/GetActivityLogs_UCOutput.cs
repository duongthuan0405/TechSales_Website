using System.Text.Json;

namespace ReportingModule.Application.UseCases.ActivityLogs.GetActivityLogs;

internal sealed record GetActivityLogs_UCOutput(
    List<GetActivityLogs_UCOutput.Item> Items, int TotalCount, int PageNumber, int PageSize)
{
    internal sealed record Item(
        Guid Id, DateTimeOffset OccurredAt, Guid? ActorUserId, string? ActorName,
        string? ActorRole, string Source, string Module, string Action, string EntityType,
        Guid? EntityId, string Result, JsonElement? Changes, string? Reason, string? TraceId);
}

using System.Text.Json;
using MediatR;
using ReportingModule.Application.Repositories;
using ReportingModule.Domain.Entities;

namespace ReportingModule.Application.UseCases.ActivityLogs.GetActivityLogs;

internal sealed class GetActivityLogs_UCHandler : IRequestHandler<GetActivityLogs_UCInput, GetActivityLogs_UCOutput>
{
    private readonly IActivityLogRepository _logs;

    public GetActivityLogs_UCHandler(IActivityLogRepository logs) => _logs = logs;

    public async Task<GetActivityLogs_UCOutput> Handle(GetActivityLogs_UCInput input, CancellationToken cancellationToken)
    {
        (List<ActivityLog> rows, int totalCount) = await _logs.GetPageAsync(
            input.ActorUserId,
            input.Source?.Trim().ToUpperInvariant(),
            input.Module?.Trim().ToUpperInvariant(),
            input.Action?.Trim().ToUpperInvariant(),
            input.EntityType?.Trim(),
            input.EntityId,
            input.Result?.Trim().ToUpperInvariant(),
            input.From?.ToUniversalTime(), input.To?.ToUniversalTime(),
            input.PageNumber, input.PageSize, cancellationToken);

        List<GetActivityLogs_UCOutput.Item> items = rows.Select(row => new GetActivityLogs_UCOutput.Item(
            row.Id, row.OccurredAt, row.ActorUserId, row.ActorName, row.ActorRole,
            row.Source, row.Module, row.Action, row.EntityType, row.EntityId, row.Result,
            row.ChangesJson is null ? null : JsonSerializer.Deserialize<JsonElement>(row.ChangesJson),
            row.Reason, row.TraceId)).ToList();
        return new GetActivityLogs_UCOutput(items, totalCount, input.PageNumber, input.PageSize);
    }
}

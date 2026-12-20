using ReportingModule.Domain.Entities;

namespace ReportingModule.Application.Repositories;

internal interface IActivityLogRepository
{
    Task<(List<ActivityLog> Items, int TotalCount)> GetPageAsync(
        Guid? actorUserId, string? source, string? module, string? action, string? entityType, Guid? entityId,
        string? result, DateTimeOffset? from, DateTimeOffset? to, int pageNumber, int pageSize,
        CancellationToken cancellationToken);
}

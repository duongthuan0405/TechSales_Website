using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using ReportingModule.Application.Repositories;
using ReportingModule.Domain.Entities;
using ReportingModule.Infrastructure.Persistence.Models;

namespace ReportingModule.Infrastructure.Persistence.Repositories;

internal sealed class ActivityLogRepository : IActivityLogRepository
{
    private readonly ReportingDbContext _db;

    public ActivityLogRepository(ReportingDbContext db) => _db = db;

    public async Task<(List<ActivityLog> Items, int TotalCount)> GetPageAsync(
        Guid? actorUserId, string? source, string? module, string? action, string? entityType, Guid? entityId,
        string? result, DateTimeOffset? from, DateTimeOffset? to, int pageNumber, int pageSize,
        CancellationToken cancellationToken)
    {
        IQueryable<ActivityLogDbModel> query = _db.ActivityLogs.AsNoTracking();
        if (actorUserId.HasValue) query = query.Where(log => log.ActorUserId == actorUserId);
        if (source is not null) query = query.Where(log => log.Source == source);
        if (module is not null) query = query.Where(log => log.Module == module);
        if (action is not null) query = query.Where(log => log.Action == action);
        if (entityType is not null) query = query.Where(log => log.EntityType == entityType);
        if (entityId.HasValue) query = query.Where(log => log.EntityId == entityId);
        if (result is not null) query = query.Where(log => log.Result == result);
        if (from.HasValue) query = query.Where(log => log.OccurredAt >= from.Value);
        if (to.HasValue) query = query.Where(log => log.OccurredAt <= to.Value);

        await using IDbContextTransaction transaction = await _db.Database.BeginTransactionAsync(
            IsolationLevel.RepeatableRead, cancellationToken);
        int totalCount = await query.CountAsync(cancellationToken);
        List<ActivityLog> items = await query.OrderByDescending(log => log.OccurredAt)
            .ThenByDescending(log => log.Id)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(log => new ActivityLog
            {
                Id = log.Id,
                OccurredAt = log.OccurredAt,
                ActorUserId = log.ActorUserId,
                ActorName = log.ActorName,
                ActorRole = log.ActorRole,
                Source = log.Source,
                Module = log.Module,
                Action = log.Action,
                EntityType = log.EntityType,
                EntityId = log.EntityId,
                Result = log.Result,
                ChangesJson = log.Changes,
                Reason = log.Reason,
                TraceId = log.TraceId
            })
            .ToListAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (items, totalCount);
    }
}

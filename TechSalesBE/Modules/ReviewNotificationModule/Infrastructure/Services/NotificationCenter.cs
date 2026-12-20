using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ReviewNotificationModule.Application.Ports;
using ReviewNotificationModule.Contracts;
using ReviewNotificationModule.Infrastructure.Persistence;
using ReviewNotificationModule.Infrastructure.Persistence.Models;

namespace ReviewNotificationModule.Infrastructure.Services;

internal sealed class NotificationCenter : INotificationPublisher, INotificationCenter
{
    private readonly ReviewNotificationDbContext _db;
    private readonly INotificationRealtime _realtime;
    private readonly ILogger<NotificationCenter> _logger;

    public NotificationCenter(ReviewNotificationDbContext db, INotificationRealtime realtime,
        ILogger<NotificationCenter> logger)
    {
        _db = db;
        _realtime = realtime;
        _logger = logger;
    }

    public async Task PublishAsync(Guid userId, string kind, Guid? referenceId, string title, string content,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty || title.Length > 255 || kind.Length > 30 ||
            string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(kind))
        {
            throw new ArgumentException("Notification recipient, kind and title must be valid.");
        }

        NotificationDbModel notification = new NotificationDbModel
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Kind = kind,
            RefTo = referenceId,
            Title = title,
            Content = content,
            IsRead = false,
            CreatedAt = DateTimeOffset.UtcNow
        };
        _db.Notifications.Add(notification);
        await _db.SaveChangesAsync(cancellationToken);
        await NotifyChangedAsync(userId, cancellationToken);
    }

    public async Task<NotificationPage> GetPageAsync(Guid userId, int pageNumber, int pageSize,
        CancellationToken cancellationToken)
    {
        if (pageNumber < 1 || pageSize < 1 || pageSize > 100 || (long)(pageNumber - 1) * pageSize > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(pageNumber));
        }

        IQueryable<NotificationDbModel> query = _db.Notifications.AsNoTracking().Where(item => item.UserId == userId);
        int totalCount = await query.CountAsync(cancellationToken);
        int unreadCount = await query.CountAsync(item => item.IsRead != true, cancellationToken);
        List<NotificationItem> items = await query.OrderByDescending(item => item.CreatedAt)
            .ThenByDescending(item => item.Id)
            .Skip((pageNumber - 1) * pageSize).Take(pageSize)
            .Select(item => new NotificationItem(item.Id, item.Kind, item.RefTo, item.Title ?? string.Empty,
                item.Content ?? string.Empty, item.IsRead == true, item.CreatedAt))
            .ToListAsync(cancellationToken);
        return new NotificationPage(items, totalCount, unreadCount, pageNumber, pageSize);
    }

    public async Task<bool> MarkReadAsync(Guid userId, Guid notificationId, CancellationToken cancellationToken)
    {
        int updated = await _db.Notifications.Where(item => item.UserId == userId && item.Id == notificationId
            && item.IsRead != true).ExecuteUpdateAsync(setters => setters.SetProperty(item => item.IsRead, true),
                cancellationToken);
        if (updated > 0)
        {
            await NotifyChangedAsync(userId, cancellationToken);
            return true;
        }

        return await _db.Notifications.AnyAsync(item => item.UserId == userId
            && item.Id == notificationId, cancellationToken);
    }

    public async Task<int> MarkAllReadAsync(Guid userId, CancellationToken cancellationToken)
    {
        int updated = await _db.Notifications.Where(item => item.UserId == userId && item.IsRead != true)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.IsRead, true), cancellationToken);
        if (updated > 0)
        {
            await NotifyChangedAsync(userId, cancellationToken);
        }

        return updated;
    }

    private async Task NotifyChangedAsync(Guid userId, CancellationToken cancellationToken)
    {
        try
        {
            await _realtime.NotifyChangedAsync(userId, cancellationToken);
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(error, "Notification realtime delivery failed for {UserId}", userId);
        }
    }
}

public sealed record NotificationItem(Guid Id, string? Kind, Guid? RefTo, string Title, string Content,
    bool IsRead, DateTimeOffset? CreatedAt);

public sealed record NotificationPage(List<NotificationItem> Items, int TotalCount, int UnreadCount,
    int PageNumber, int PageSize);

public interface INotificationCenter
{
    Task<NotificationPage> GetPageAsync(Guid userId, int pageNumber, int pageSize, CancellationToken cancellationToken);
    Task<bool> MarkReadAsync(Guid userId, Guid notificationId, CancellationToken cancellationToken);
    Task<int> MarkAllReadAsync(Guid userId, CancellationToken cancellationToken);
}

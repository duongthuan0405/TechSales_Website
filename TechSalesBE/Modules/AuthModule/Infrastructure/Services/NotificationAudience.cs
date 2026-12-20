using AuthModule.Contracts;
using AuthModule.Domain.Enums;
using AuthModule.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AuthModule.Infrastructure.Services;

internal sealed class NotificationAudience : INotificationAudience
{
    private readonly AuthDbContext _db;

    public NotificationAudience(AuthDbContext db)
    {
        _db = db;
    }

    public Task<List<Guid>> GetStaffIdsAsync(CancellationToken cancellationToken = default)
    {
        return _db.UserRoles.AsNoTracking()
            .Where(link => link.Role.Name == "Staff" && link.User.Status == UserStatus.ACTIVE)
            .Select(link => link.UserId).Distinct().ToListAsync(cancellationToken);
    }
}

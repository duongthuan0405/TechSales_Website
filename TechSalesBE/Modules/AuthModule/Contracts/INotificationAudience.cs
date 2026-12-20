namespace AuthModule.Contracts;

public interface INotificationAudience
{
    Task<List<Guid>> GetStaffIdsAsync(CancellationToken cancellationToken = default);
}

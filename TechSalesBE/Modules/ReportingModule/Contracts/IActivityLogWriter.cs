namespace ReportingModule.Contracts;

public interface IActivityLogWriter
{
    Task<Guid> WriteAsync(ActivityLogEntry entry, CancellationToken cancellationToken = default);
}

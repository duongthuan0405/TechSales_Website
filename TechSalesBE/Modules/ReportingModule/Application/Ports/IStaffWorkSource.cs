using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Application.Ports;

public interface IStaffWorkSource
{
    Task<StaffWorkCounts> ReadAsync(CancellationToken cancellationToken);
}

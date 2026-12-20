using ReportingModule.Application.Exceptions;
using ReportingModule.Application.Ports;
using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Infrastructure;

internal sealed class UnavailableStaffWorkSource : IStaffWorkSource
{
    public Task<StaffWorkCounts> ReadAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromException<StaffWorkCounts>(new StaffWorkSourceUnavailableException());
    }
}

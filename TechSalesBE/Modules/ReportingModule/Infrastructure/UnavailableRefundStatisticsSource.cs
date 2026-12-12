using ReportingModule.Application.Exceptions;
using ReportingModule.Application.Ports;
using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Infrastructure;

internal sealed class UnavailableRefundStatisticsSource : IRefundStatisticsSource
{
    public Task<RefundStatisticsSourceData> ReadAsync(DateTimeOffset fromInclusive, DateTimeOffset toExclusive,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromException<RefundStatisticsSourceData>(new RefundStatisticsSourceUnavailableException());
    }
}

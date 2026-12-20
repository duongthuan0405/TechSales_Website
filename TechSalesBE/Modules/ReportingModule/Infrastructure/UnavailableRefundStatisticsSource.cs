using ReportingModule.Application.Exceptions;
using ReportingModule.Application.Ports;
using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Infrastructure;

internal sealed class UnavailableRefundStatisticsSource : IRefundStatisticsSource
{
    public Task<RefundStatisticsSourceData> ReadAsync(DateTimeOffset fromInclusive, DateTimeOffset toExclusive,
        CancellationToken cancellationToken)
    {
        // Chờ contract đọc Refund theo hai mốc, liên kết đơn nguồn và Payment ORDER SUCCESS lịch sử.
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromException<RefundStatisticsSourceData>(new RefundStatisticsSourceUnavailableException());
    }
}

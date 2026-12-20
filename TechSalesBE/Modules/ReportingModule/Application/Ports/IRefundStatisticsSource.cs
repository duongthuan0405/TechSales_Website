using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Application.Ports;

public interface IRefundStatisticsSource
{
    // Đọc SUCCESS theo CompletedAt và PENDING/FAILED/CANCELLED theo CreatedAt.
    // Cung cấp đơn nguồn của cả hai tập và mọi Payment ORDER SUCCESS liên quan, kể cả ngoài kỳ.
    Task<RefundStatisticsSourceData> ReadAsync(DateTimeOffset fromInclusive, DateTimeOffset toExclusive,
        CancellationToken cancellationToken);
}

using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Application.Ports;

public interface IRevenueSource
{
    // Bao gồm nguồn có thể ghi nhận trong kỳ, đơn nguồn của mọi Refund SUCCESS trong kỳ
    // và mọi Payment SUCCESS liên quan, kể cả các giao dịch thu ngoài kỳ.
    Task<RevenueSourceData> ReadAsync(DateTimeOffset fromInclusive, DateTimeOffset toExclusive,
        CancellationToken cancellationToken);
}

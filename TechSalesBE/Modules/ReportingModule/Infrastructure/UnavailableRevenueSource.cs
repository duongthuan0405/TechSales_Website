using ReportingModule.Application.Exceptions;
using ReportingModule.Application.Ports;
using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Infrastructure;

internal sealed class UnavailableRevenueSource : IRevenueSource
{
    public Task<RevenueSourceData> ReadAsync(DateTimeOffset fromInclusive, DateTimeOffset toExclusive,
        CancellationToken cancellationToken)
    {
        // Chờ mốc DeliveredAt thật từ Ordering, phí chốt và mốc bàn giao từ AfterSale,
        // cùng contract Payment/Refund SUCCESS theo kỳ và theo ID nguồn.
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromException<RevenueSourceData>(new RevenueSourceUnavailableException());
    }
}

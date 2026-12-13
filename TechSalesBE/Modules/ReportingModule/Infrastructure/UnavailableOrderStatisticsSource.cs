using ReportingModule.Application.Exceptions;
using ReportingModule.Application.Ports;
using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Infrastructure;

internal sealed class UnavailableOrderStatisticsSource : IOrderStatisticsSource, IOrderStatisticsPayments
{
    public Task<List<StatisticsOrder>> ReadOrdersAsync(DateTimeOffset fromInclusive, DateTimeOffset toExclusive,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromException<List<StatisticsOrder>>(new OrderStatisticsSourceUnavailableException());
    }

    public Task<List<SuccessfulOrderPayment>> ReadSuccessfulPaymentsAsync(List<Guid> orderIds,
        CancellationToken cancellationToken)
    {
        // Chờ contract PaymentRefund đọc Payment ORDER SUCCESS kèm Amount theo lô OrderId.
        // Contract tra trạng thái hiện có thiếu số tiền của giao dịch.
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromException<List<SuccessfulOrderPayment>>(new OrderStatisticsSourceUnavailableException());
    }
}

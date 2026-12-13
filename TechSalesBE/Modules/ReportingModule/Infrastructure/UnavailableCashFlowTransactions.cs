using ReportingModule.Application.Exceptions;
using ReportingModule.Application.Ports;
using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Infrastructure;

internal sealed class UnavailableCashFlowTransactions : ICashFlowTransactions
{
    public Task<CashFlowTransactions> ReadAsync(DateTimeOffset fromInclusive, DateTimeOffset toExclusive,
        CancellationToken cancellationToken)
    {
        // Chờ contract PaymentRefund đọc Payment/Refund SUCCESS theo CompletedAt và báo bản ghi thiếu mốc.
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromException<CashFlowTransactions>(new CashFlowSourceUnavailableException());
    }
}

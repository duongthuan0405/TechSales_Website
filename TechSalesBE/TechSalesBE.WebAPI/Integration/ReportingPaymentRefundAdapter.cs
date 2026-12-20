using PaymentRefundModule.Contracts;
using ReportingModule.Application.Exceptions;
using ReportingModule.Application.Ports;
using ReportingModule.Domain.ValueObjects;

namespace TechSalesBE.WebAPI.Integration;

internal sealed class ReportingPaymentRefundAdapter : ICashFlowTransactions, IOrderStatisticsPayments
{
    private readonly IPaymentRefundReportingQuery _payments;

    public ReportingPaymentRefundAdapter(IPaymentRefundReportingQuery payments)
    {
        _payments = payments;
    }

    public async Task<CashFlowTransactions> ReadAsync(DateTimeOffset fromInclusive, DateTimeOffset toExclusive,
        CancellationToken cancellationToken)
    {
        try
        {
            List<ReportingPaymentTransaction> payments = await _payments.GetSuccessfulPaymentsInPeriodAsync(
                fromInclusive, toExclusive, cancellationToken);
            List<ReportingRefundTransaction> refunds = await _payments.GetSuccessfulRefundsInPeriodAsync(
                fromInclusive, toExclusive, cancellationToken);

            return new CashFlowTransactions(
                payments.Select(row => new CashFlowPayment(row.Id, row.Type, GetPaymentSourceId(row), row.Amount,
                    row.CompletedAt)).ToList(),
                refunds.Select(row => new CashFlowRefund(row.Id, row.Type, row.OrderId, row.ReturnTicketId, row.Amount,
                    row.CompletedAt)).ToList());
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new CashFlowSourceUnavailableException(exception);
        }
    }

    public async Task<List<SuccessfulOrderPayment>> ReadSuccessfulPaymentsAsync(List<Guid> orderIds,
        CancellationToken cancellationToken)
    {
        try
        {
            List<ReportingPaymentTransaction> payments = await _payments.GetSuccessfulPaymentsBySourcesAsync(
                orderIds, [], cancellationToken);
            return payments.Select(row => new SuccessfulOrderPayment(
                row.Type == "ORDER" ? GetPaymentSourceId(row).GetValueOrDefault() : Guid.Empty, row.Amount)).ToList();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new OrderStatisticsSourceUnavailableException(exception);
        }
    }

    internal static Guid? GetPaymentSourceId(ReportingPaymentTransaction payment)
    {
        return payment.Type switch
        {
            "ORDER" when !payment.RepairTicketId.HasValue => payment.OrderId,
            "REPAIR" when !payment.OrderId.HasValue => payment.RepairTicketId,
            _ => null
        };
    }
}

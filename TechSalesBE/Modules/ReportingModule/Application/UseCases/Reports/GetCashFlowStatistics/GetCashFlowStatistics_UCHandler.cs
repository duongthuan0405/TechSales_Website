using MediatR;
using Microsoft.Extensions.Logging;
using ReportingModule.Application.Ports;
using ReportingModule.Domain.Rules;
using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Application.UseCases.Reports.GetCashFlowStatistics;

internal sealed class GetCashFlowStatistics_UCHandler
    : IRequestHandler<GetCashFlowStatistics_UCInput, GetCashFlowStatistics_UCOutput>
{
    private readonly ICashFlowTransactions _transactions;
    private readonly ILogger<GetCashFlowStatistics_UCHandler> _logger;

    public GetCashFlowStatistics_UCHandler(ICashFlowTransactions transactions,
        ILogger<GetCashFlowStatistics_UCHandler> logger)
    {
        _transactions = transactions;
        _logger = logger;
    }

    public async Task<GetCashFlowStatistics_UCOutput> Handle(GetCashFlowStatistics_UCInput request,
        CancellationToken cancellationToken)
    {
        ReportPeriod period = new ReportPeriod(ReportPeriod.ParseDate(request.FromDate),
            ReportPeriod.ParseDate(request.ToDate));
        CashFlowTransactions transactions = await _transactions.ReadAsync(period.FromInclusive, period.ToExclusive,
            cancellationToken);
        CashFlowTotals totals = CashFlowRules.Calculate(transactions, period);

        foreach (CashFlowPayment payment in totals.RepeatedCollections)
        {
            _logger.LogWarning(
                "Đối soát thu tiền trùng nguồn trong báo cáo. PaymentId: {PaymentId}, loại: {PaymentType}, nguồn: {SourceId}.",
                payment.Id, payment.Type, payment.SourceId);
        }

        return new GetCashFlowStatistics_UCOutput(totals.OrderCollectedAmount, totals.RepairCollectedAmount,
            totals.TotalCollectedAmount, totals.ReturnRefundAmount, totals.CancellationRefundAmount,
            totals.TotalRefundedAmount, totals.NetCollectedAmount, totals.SuccessfulPaymentCount,
            totals.SuccessfulRefundCount);
    }
}

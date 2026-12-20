using ReportingModule.Domain.Rules;

namespace ReportingModule.Application.UseCases.Reports.GetRefundStatistics;

internal sealed record GetRefundStatistics_UCOutput(long SuccessfulReturnRefundAmount, long CancelledOrderRefundAmount,
    long TotalSuccessfulRefundAmount, long RecognizedRevenueRefundAmount, long PendingRefundAmount,
    List<RefundStatisticsGroup> SuccessfulRefundsInPeriod, List<RefundStatisticsGroup> NonSuccessfulRefundsCreatedInPeriod);

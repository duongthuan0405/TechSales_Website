namespace ReportingModule.Application.UseCases.Reports.GetCashFlowStatistics;

internal sealed record GetCashFlowStatistics_UCOutput(long OrderCollectedAmount, long RepairCollectedAmount,
    long TotalCollectedAmount, long ReturnRefundAmount, long CancellationRefundAmount, long TotalRefundedAmount,
    long NetCollectedAmount, int SuccessfulPaymentCount, int SuccessfulRefundCount);

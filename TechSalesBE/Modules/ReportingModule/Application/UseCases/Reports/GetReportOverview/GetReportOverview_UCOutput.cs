namespace ReportingModule.Application.UseCases.Reports.GetReportOverview;

internal sealed record GetReportOverview_UCOutput(long SalesRevenue, long RepairRevenue, long GrossRevenue,
    long RecognizedRevenueRefundAmount, long NetRevenue, int RecognizedOrderCount, int RecognizedRepairCount);

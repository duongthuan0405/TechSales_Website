using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Domain.Rules;

internal static class RefundStatisticsRules
{
    internal static RefundStatisticsTotals Calculate(RefundStatisticsSourceData source, ReportPeriod period)
    {
        RevenueSourceData data = new RevenueSourceData(source.Orders, [], source.Payments, source.SuccessfulRefunds);
        RecognizedRevenue revenue = RevenueRecognitionRules.Recognize(data, period);

        Dictionary<Guid, RevenueOrder> orders = RevenueRecognitionRules.Index(source.Orders, order => order.Id);
        Dictionary<Guid, CashFlowRefund> successful = RevenueRecognitionRules.Index(source.SuccessfulRefunds,
            refund => refund.Id);
        List<CashFlowRefund> completedInPeriod = successful.Values
            .Where(refund => period.Contains(refund.CompletedAt!.Value))
            .ToList();
        List<NonSuccessfulRefund> createdInPeriod = RevenueRecognitionRules
            .Index(source.NonSuccessfulRefunds, refund => refund.Id).Values
            .Where(refund => period.Contains(refund.CreatedAt))
            .ToList();

        foreach (NonSuccessfulRefund refund in createdInPeriod)
        {
            if (successful.ContainsKey(refund.Id) || refund.Status is not ("PENDING" or "FAILED" or "CANCELLED")
                || !RevenueRecognitionRules.IsValidRefundSource(orders, refund.Type, refund.OrderId,
                    refund.ReturnTicketId, refund.Amount))
            {
                throw RevenueRecognitionRules.InvalidData();
            }
        }

        List<RefundStatisticsGroup> successfulGroups = completedInPeriod
            .GroupBy(refund => refund.Type!)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => new RefundStatisticsGroup(group.Key, "SUCCESS", group.Count(), group.Sum(refund => refund.Amount)))
            .ToList();
        List<RefundStatisticsGroup> nonSuccessfulGroups = createdInPeriod
            .GroupBy(refund => (Type: refund.Type!, Status: refund.Status!))
            .OrderBy(group => group.Key.Type, StringComparer.Ordinal)
            .ThenBy(group => group.Key.Status, StringComparer.Ordinal)
            .Select(group => new RefundStatisticsGroup(group.Key.Type, group.Key.Status, group.Count(),
                group.Sum(refund => refund.Amount)))
            .ToList();

        long returned = successfulGroups.Where(group => group.Type == "ORDER_RETURN").Sum(group => group.Amount);
        long cancelled = successfulGroups.Where(group => group.Type == "ORDER_CANCELATION").Sum(group => group.Amount);
        long pending = nonSuccessfulGroups.Where(group => group.Status == "PENDING").Sum(group => group.Amount);
        return new RefundStatisticsTotals(returned, cancelled, checked(returned + cancelled),
            revenue.Refunds.Sum(refund => refund.Amount), pending, successfulGroups, nonSuccessfulGroups);
    }
}

internal sealed record RefundStatisticsGroup(string Type, string Status, int Count, long Amount);

internal sealed record RefundStatisticsTotals(long SuccessfulReturnRefundAmount, long CancelledOrderRefundAmount,
    long TotalSuccessfulRefundAmount, long RecognizedRevenueRefundAmount, long PendingRefundAmount,
    List<RefundStatisticsGroup> SuccessfulRefundsInPeriod, List<RefundStatisticsGroup> NonSuccessfulRefundsCreatedInPeriod);

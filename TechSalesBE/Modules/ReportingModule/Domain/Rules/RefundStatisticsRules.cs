using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Domain.Rules;

internal static class RefundStatisticsRules
{
    internal static RefundStatisticsTotals Calculate(RefundStatisticsSourceData source, ReportPeriod period)
    {
        Dictionary<Guid, RevenueOrder> orders = RevenueRecognitionRules.Index(source.Orders, order => order.Id);
        Dictionary<Guid, CashFlowRefund> successful = RevenueRecognitionRules.Index(source.SuccessfulRefunds,
            refund => refund.Id);
        if (successful.Values.Any(refund => !refund.CompletedAt.HasValue))
        {
            throw RevenueRecognitionRules.InvalidData();
        }

        List<CashFlowRefund> completedInPeriod = successful.Values
            .Where(refund => period.Contains(refund.CompletedAt!.Value))
            .ToList();
        if (completedInPeriod.Any(refund => !RevenueRecognitionRules.IsValidRefundSource(
            orders, refund.Type, refund.OrderId, refund.ReturnTicketId, refund.Amount)))
        {
            throw RevenueRecognitionRules.InvalidData();
        }

        long revenueOffset = CalculateRevenueOffset(source.Payments, orders, completedInPeriod, period);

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
            revenueOffset, pending, successfulGroups, nonSuccessfulGroups);
    }

    private static long CalculateRevenueOffset(List<RevenuePayment> sourcePayments, Dictionary<Guid, RevenueOrder> orders,
        List<CashFlowRefund> completed, ReportPeriod period)
    {
        Dictionary<Guid, RevenuePayment> payments = RevenueRecognitionRules.Index(sourcePayments, payment => payment.Id);
        if (payments.Values.Any(payment => payment.SourceId == Guid.Empty || payment.Amount < 0
            || payment.Type != RevenuePaymentType.ORDER))
        {
            throw RevenueRecognitionRules.InvalidData();
        }

        HashSet<(Guid Id, long Amount)> paidExactly = payments.Values
            .Select(payment => (payment.SourceId, payment.Amount)).ToHashSet();
        List<CashFlowRefund> eligible = completed.Where(refund => refund.Type == "ORDER_RETURN"
            && paidExactly.Contains((refund.OrderId!.Value, orders[refund.OrderId.Value].TotalAmount))).ToList();
        HashSet<Guid> eligibleOrderIds = eligible.Select(refund => refund.OrderId!.Value).ToHashSet();
        RevenueSourceData data = new RevenueSourceData(eligibleOrderIds.Select(id => orders[id]).ToList(),
            [], payments.Values.Where(payment => eligibleOrderIds.Contains(payment.SourceId)).ToList(), eligible);
        return RevenueRecognitionRules.Recognize(data, period).Refunds.Sum(refund => refund.Amount);
    }
}

internal sealed record RefundStatisticsGroup(string Type, string Status, int Count, long Amount);

internal sealed record RefundStatisticsTotals(long SuccessfulReturnRefundAmount, long CancelledOrderRefundAmount,
    long TotalSuccessfulRefundAmount, long RecognizedRevenueRefundAmount, long PendingRefundAmount,
    List<RefundStatisticsGroup> SuccessfulRefundsInPeriod, List<RefundStatisticsGroup> NonSuccessfulRefundsCreatedInPeriod);

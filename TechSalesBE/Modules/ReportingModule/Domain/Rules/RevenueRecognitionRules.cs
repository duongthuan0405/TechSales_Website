using CommonModule.Domain.Exceptions;
using ReportingModule.Domain.Exceptions;
using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Domain.Rules;

internal static class RevenueRecognitionRules
{
    internal static RecognizedRevenue Recognize(RevenueSourceData data, ReportPeriod period)
    {
        Dictionary<Guid, RevenueOrder> orders = Index(data.Orders, order => order.Id);
        Dictionary<Guid, RevenueRepair> repairTickets = Index(data.Repairs, repair => repair.Id);
        Dictionary<Guid, RevenuePayment> payments = Index(data.Payments, payment => payment.Id);
        if (payments.Values.Any(payment => payment.SourceId == Guid.Empty || payment.Amount < 0
            || !payment.PaidAt.HasValue || !Enum.IsDefined(payment.Type)))
        {
            throw InvalidData();
        }

        if (payments.Values.Any(payment => payment.Type == RevenuePaymentType.REPAIR
            && period.Contains(payment.PaidAt!.Value) && !repairTickets.ContainsKey(payment.SourceId)))
        {
            throw InvalidData(DomainExceptionMessage.MissingPaidRepairTicket);
        }

        var bySource = payments.Values.ToLookup(payment => (payment.Type, payment.SourceId));
        Dictionary<Guid, RevenueEntry> sales = new Dictionary<Guid, RevenueEntry>();
        List<RevenueEntry> repairs = [];
        List<RevenueEntry> refunds = [];
        List<RevenuePayment> duplicatePayments = [];

        foreach (RevenueOrder order in orders.Values)
        {
            if (order.TotalAmount < 0 || !Enum.IsDefined(order.Status))
            {
                throw InvalidData();
            }

            if (order.Status != ReportOrderStatus.DELIVERED)
            {
                continue;
            }

            DateTimeOffset? paidAt = FirstPayment(bySource[(RevenuePaymentType.ORDER, order.Id)],
                order.TotalAmount, duplicatePayments);
            if (!paidAt.HasValue)
            {
                continue;
            }

            if (!order.DeliveredAt.HasValue)
            {
                if (paidAt.Value >= period.ToExclusive)
                {
                    continue;
                }

                throw InvalidData(DomainExceptionMessage.MissingOrderDeliveryTime);
            }

            sales.Add(order.Id, new RevenueEntry(order.Id, order.TotalAmount, Later(order.DeliveredAt.Value, paidAt.Value)));
        }

        foreach (RevenueRepair repair in repairTickets.Values)
        {
            if (repair.Items.Count == 0 || repair.Items.Any(item => !item.IsCompletedOrCancelled
                || !item.DeliveredToCustomerAt.HasValue || !item.FinalAmount.HasValue))
            {
                continue;
            }

            if (repair.Items.Any(item => item.FinalAmount < 0))
            {
                throw InvalidData();
            }

            long fee = repair.Items.Sum(item => item.FinalAmount!.Value);
            if (fee == 0)
            {
                continue;
            }

            DateTimeOffset? paidAt = FirstPayment(bySource[(RevenuePaymentType.REPAIR, repair.Id)],
                fee, duplicatePayments);
            if (paidAt.HasValue)
            {
                DateTimeOffset lastDelivery = repair.Items.Max(item => item.DeliveredToCustomerAt!.Value);
                repairs.Add(new RevenueEntry(repair.Id, fee, Later(lastDelivery, paidAt.Value)));
            }
        }

        foreach (CashFlowRefund refund in Index(data.Refunds, refund => refund.Id).Values)
        {
            if (!refund.CompletedAt.HasValue)
            {
                throw InvalidData();
            }

            if (!period.Contains(refund.CompletedAt.Value))
            {
                continue;
            }

            if (!IsValidRefundSource(orders, refund.Type, refund.OrderId, refund.ReturnTicketId, refund.Amount))
            {
                throw InvalidData();
            }

            if (refund.Type == "ORDER_RETURN" && sales.TryGetValue(refund.OrderId!.Value, out RevenueEntry? sale)
                && sale.At <= refund.CompletedAt.Value)
            {
                refunds.Add(new RevenueEntry(refund.Id, refund.Amount, refund.CompletedAt.Value));
            }
        }

        return new RecognizedRevenue(sales.Values.Where(entry => period.Contains(entry.At)).ToList(),
            repairs.Where(entry => period.Contains(entry.At)).ToList(), refunds, duplicatePayments);
    }

    private static DateTimeOffset? FirstPayment(IEnumerable<RevenuePayment> payments, long amount,
        List<RevenuePayment> duplicatePayments)
    {
        List<RevenuePayment> successful = payments.ToList();
        if (successful.Count > 1)
        {
            duplicatePayments.AddRange(successful);
        }

        return successful.Where(payment => payment.Amount == amount).Select(payment => payment.PaidAt).Min();
    }

    private static DateTimeOffset Later(DateTimeOffset first, DateTimeOffset second)
    {
        return first >= second ? first : second;
    }

    internal static bool IsValidRefundSource(Dictionary<Guid, RevenueOrder> orders, string? type, Guid? orderId,
        Guid? returnTicketId, long amount)
    {
        if (amount < 0 || !orderId.HasValue || !orders.TryGetValue(orderId.Value, out RevenueOrder? order))
        {
            return false;
        }

        return type switch
        {
            "ORDER_CANCELATION" => order.Status == ReportOrderStatus.CANCELLED && !returnTicketId.HasValue,
            "ORDER_RETURN" => order.Status == ReportOrderStatus.DELIVERED
                && returnTicketId.HasValue && returnTicketId.Value != Guid.Empty,
            _ => false
        };
    }

    internal static Dictionary<Guid, T> Index<T>(List<T> rows, Func<T, Guid> getId)
    {
        Dictionary<Guid, T> indexed = new Dictionary<Guid, T>();
        foreach (T row in rows)
        {
            Guid id = getId(row);
            if (id == Guid.Empty || (!indexed.TryAdd(id, row) && !EqualityComparer<T>.Default.Equals(indexed[id], row)))
            {
                throw InvalidData();
            }
        }

        return indexed;
    }

    internal static DomainException InvalidData(string message = DomainExceptionMessage.InvalidRevenueSourceData)
    {
        return new DomainException(DomainExceptionCode.InvalidRevenueSourceData, message);
    }
}

internal sealed record RevenueEntry(Guid SourceId, long Amount, DateTimeOffset At);

internal sealed record RecognizedRevenue(List<RevenueEntry> Sales, List<RevenueEntry> Repairs,
    List<RevenueEntry> Refunds, List<RevenuePayment> DuplicatePayments);

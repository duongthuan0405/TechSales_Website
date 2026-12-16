using CommonModule.Domain.Exceptions;
using ReportingModule.Domain.Exceptions;
using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Domain.Rules;

internal static class OrderStatisticsRules
{
    internal static List<StatisticsOrder> SelectOrders(List<StatisticsOrder> rows, ReportPeriod period)
    {
        Dictionary<Guid, StatisticsOrder> orders = new Dictionary<Guid, StatisticsOrder>();

        foreach (StatisticsOrder row in rows)
        {
            if (!period.Contains(row.CreatedAt))
            {
                continue;
            }

            if (row.Id == Guid.Empty || !Enum.IsDefined(row.Status) || row.TotalAmount < 0)
            {
                throw InvalidSourceData();
            }

            if (!orders.TryAdd(row.Id, row) && orders[row.Id] != row)
            {
                throw InvalidSourceData();
            }
        }

        return orders.Values.ToList();
    }

    internal static List<Guid> SelectDeliveredOrderIds(List<StatisticsOrder> orders)
    {
        return orders.Where(order => order.Status == ReportOrderStatus.DELIVERED)
            .Select(order => order.Id)
            .ToList();
    }

    internal static OrderStatisticsTotals Calculate(List<StatisticsOrder> orders, List<SuccessfulOrderPayment> payments)
    {
        if (payments.Any(payment => payment.OrderId == Guid.Empty || payment.Amount < 0))
        {
            throw InvalidSourceData();
        }

        Dictionary<ReportOrderStatus, int> counts = Enum.GetValues<ReportOrderStatus>()
            .ToDictionary(status => status, _ => 0);
        HashSet<(Guid OrderId, long Amount)> paidOrders = payments
            .Select(payment => (payment.OrderId, payment.Amount))
            .ToHashSet();
        long pendingValue = 0;
        int deliveredAndPaidCount = 0;

        foreach (StatisticsOrder order in orders)
        {
            counts[order.Status]++;
            if (order.Status == ReportOrderStatus.PENDING || order.Status == ReportOrderStatus.APPROVED)
            {
                pendingValue = checked(pendingValue + order.TotalAmount);
            }

            if (order.Status == ReportOrderStatus.DELIVERED && paidOrders.Contains((order.Id, order.TotalAmount)))
            {
                deliveredAndPaidCount++;
            }
        }

        List<OrderStatusCount> byStatus = counts
            .Select(entry => new OrderStatusCount(entry.Key.ToString(), entry.Value))
            .ToList();

        return new OrderStatisticsTotals(orders.Count, byStatus, pendingValue, deliveredAndPaidCount);
    }

    private static DomainException InvalidSourceData()
    {
        return new DomainException(DomainExceptionCode.InvalidOrderStatisticsSourceData,
            DomainExceptionMessage.InvalidOrderStatisticsSourceData);
    }
}

internal sealed record OrderStatisticsTotals(int TotalOrders, List<OrderStatusCount> OrdersByStatus,
    long PendingOrderValue, int DeliveredAndPaidOrderCount);

internal sealed record OrderStatusCount(string Status, int Count);

using OrderingModule.Contracts;
using PaymentRefundModule.Contracts;
using ReportingModule.Domain.ValueObjects;

namespace TechSalesBE.WebAPI.Integration;

internal sealed class ReportingRevenueInputs
{
    private const int BatchSize = 500;
    private readonly IOrderReportingQuery _orders;
    private readonly IPaymentRefundReportingQuery _payments;

    public ReportingRevenueInputs(IOrderReportingQuery orders, IPaymentRefundReportingQuery payments)
    {
        _orders = orders;
        _payments = payments;
    }

    public async Task<List<RevenueOrder>> ReadOrdersAsync(DateTimeOffset toExclusive, List<Guid> linkedOrderIds,
        CancellationToken cancellationToken)
    {
        List<OrderReportingRow> candidates = await _orders.GetDeliveredCreatedBeforeAsync(toExclusive, cancellationToken);
        HashSet<Guid> candidateIds = candidates.Select(row => row.Id).ToHashSet();
        foreach (Guid[] batch in linkedOrderIds.Where(id => !candidateIds.Contains(id)).Chunk(BatchSize))
        {
            candidates.AddRange(await _orders.GetByIdsAsync(batch.ToList(), cancellationToken));
        }

        return candidates.Select(ToRevenueOrder).ToList();
    }

    public async Task<List<RevenuePayment>> ReadPaymentsAsync(List<Guid> orderIds, List<Guid> repairIds,
        CancellationToken cancellationToken)
    {
        List<ReportingPaymentTransaction> rows = [];
        foreach (Guid[] batch in orderIds.Distinct().Chunk(BatchSize))
        {
            rows.AddRange(await _payments.GetSuccessfulPaymentsBySourcesAsync(batch.ToList(), [], cancellationToken));
        }

        foreach (Guid[] batch in repairIds.Distinct().Chunk(BatchSize))
        {
            rows.AddRange(await _payments.GetSuccessfulPaymentsBySourcesAsync([], batch.ToList(), cancellationToken));
        }

        return rows.Distinct().Select(ToRevenuePayment).ToList();
    }

    internal static RevenueOrder ToRevenueOrder(OrderReportingRow row)
    {
        return new RevenueOrder(row.Id, Enum.Parse<ReportOrderStatus>(row.Status), row.TotalAmount, row.DeliveredAt);
    }

    internal static RevenuePayment ToRevenuePayment(ReportingPaymentTransaction row)
    {
        return new RevenuePayment(row.Id, row.Type == "REPAIR" ? RevenuePaymentType.REPAIR : RevenuePaymentType.ORDER,
            ReportingPaymentRefundAdapter.GetPaymentSourceId(row).GetValueOrDefault(), row.Amount, row.CompletedAt);
    }
}

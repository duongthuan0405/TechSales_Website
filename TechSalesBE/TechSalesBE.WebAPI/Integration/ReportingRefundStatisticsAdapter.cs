using AfterSaleModule.Contracts;
using OrderingModule.Contracts;
using PaymentRefundModule.Contracts;
using ReportingModule.Application.Exceptions;
using ReportingModule.Application.Ports;
using ReportingModule.Domain.ValueObjects;

namespace TechSalesBE.WebAPI.Integration;

internal sealed class ReportingRefundStatisticsAdapter : IRefundStatisticsSource
{
    private readonly IPaymentRefundReportingQuery _payments;
    private readonly IOrderReportingQuery _orders;
    private readonly IAfterSaleReportingQuery _afterSale;

    public ReportingRefundStatisticsAdapter(IPaymentRefundReportingQuery payments, IOrderReportingQuery orders,
        IAfterSaleReportingQuery afterSale)
    {
        _payments = payments;
        _orders = orders;
        _afterSale = afterSale;
    }

    public async Task<RefundStatisticsSourceData> ReadAsync(DateTimeOffset fromInclusive, DateTimeOffset toExclusive,
        CancellationToken cancellationToken)
    {
        try
        {
            List<ReportingRefundTransaction> successful = await _payments.GetSuccessfulRefundsInPeriodAsync(
                fromInclusive, toExclusive, cancellationToken);
            List<ReportingRefundTransaction> pending = await _payments.GetNonSuccessfulRefundsCreatedInPeriodAsync(
                fromInclusive, toExclusive, cancellationToken);
            List<ReportingRefundTransaction> all = successful.Concat(pending).ToList();
            if (all.Count == 0)
            {
                return new RefundStatisticsSourceData([], [], [], []);
            }

            List<Guid> orderIds = all.Where(row => row.OrderId.HasValue).Select(row => row.OrderId!.Value)
                .Distinct().ToList();
            List<OrderReportingRow> orders = await _orders.GetByIdsAsync(orderIds, cancellationToken);
            Dictionary<Guid, Guid> returnOrders = await ReadReturnOrdersAsync(_afterSale, all, cancellationToken);

            List<Guid> returnedOrderIds = successful.Where(row => row.Type == "ORDER_RETURN" && row.OrderId.HasValue)
                .Select(row => row.OrderId!.Value).Distinct().ToList();
            List<ReportingPaymentTransaction> payments = await _payments.GetSuccessfulPaymentsBySourcesAsync(
                returnedOrderIds, [], cancellationToken);

            return new RefundStatisticsSourceData(
                orders.Select(ReportingRevenueInputs.ToRevenueOrder).ToList(),
                payments.Select(ReportingRevenueInputs.ToRevenuePayment).ToList(),
                successful.Select(row => new CashFlowRefund(row.Id, row.Type, GetVerifiedOrderId(row, returnOrders),
                    row.ReturnTicketId, row.Amount, row.CompletedAt)).ToList(),
                pending.Select(row => new NonSuccessfulRefund(row.Id, row.Type, GetVerifiedOrderId(row, returnOrders),
                    row.ReturnTicketId, row.Status, row.Amount, row.CreatedAt)).ToList());
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new RefundStatisticsSourceUnavailableException(exception);
        }
    }

    internal static async Task<Dictionary<Guid, Guid>> ReadReturnOrdersAsync(IAfterSaleReportingQuery afterSale,
        List<ReportingRefundTransaction> refunds, CancellationToken cancellationToken)
    {
        List<Guid> ids = refunds.Where(row => row.Type == "ORDER_RETURN" && row.ReturnTicketId.HasValue)
            .Select(row => row.ReturnTicketId!.Value).Distinct().ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, Guid>();
        }

        List<ReturnReportingLink> links = await afterSale.GetReturnLinksAsync(ids, cancellationToken);
        return links.ToDictionary(row => row.ReturnTicketId, row => row.OrderId);
    }

    internal static Guid? GetVerifiedOrderId(ReportingRefundTransaction refund, Dictionary<Guid, Guid> returnOrders)
    {
        if (refund.Type == "ORDER_RETURN" && (!refund.ReturnTicketId.HasValue
            || !returnOrders.TryGetValue(refund.ReturnTicketId.Value, out Guid orderId) || orderId != refund.OrderId))
        {
            return null;
        }

        return refund.OrderId;
    }
}

using AfterSaleModule.Contracts;
using PaymentRefundModule.Contracts;
using ReportingModule.Application.Exceptions;
using ReportingModule.Application.Ports;
using ReportingModule.Domain.ValueObjects;

namespace TechSalesBE.WebAPI.Integration;

internal sealed class ReportingRevenueAdapter : IRevenueSource
{
    private readonly ReportingRevenueInputs _inputs;
    private readonly IPaymentRefundReportingQuery _payments;
    private readonly IAfterSaleReportingQuery _afterSale;

    public ReportingRevenueAdapter(ReportingRevenueInputs inputs, IPaymentRefundReportingQuery payments,
        IAfterSaleReportingQuery afterSale)
    {
        _inputs = inputs;
        _payments = payments;
        _afterSale = afterSale;
    }

    public async Task<RevenueSourceData> ReadAsync(DateTimeOffset fromInclusive, DateTimeOffset toExclusive,
        CancellationToken cancellationToken)
    {
        try
        {
            List<ReportingRefundTransaction> succeeded = await _payments.GetSuccessfulRefundsInPeriodAsync(
                fromInclusive, toExclusive, cancellationToken);
            List<Guid> linkedOrders = succeeded.Where(row => row.OrderId.HasValue)
                .Select(row => row.OrderId!.Value).Distinct().ToList();
            List<RevenueOrder> orders = await _inputs.ReadOrdersAsync(toExclusive, linkedOrders, cancellationToken);

            List<ReportingPaymentTransaction> inPeriodPayments = await _payments.GetSuccessfulPaymentsInPeriodAsync(
                fromInclusive, toExclusive, cancellationToken);
            List<Guid> paidRepairIds = inPeriodPayments.Where(row => row.Type == "REPAIR" && row.RepairTicketId.HasValue)
                .Select(row => row.RepairTicketId!.Value).Distinct().ToList();
            List<RepairReportingTicket> repairRows = await _afterSale.GetRepairCandidatesAsync(
                fromInclusive, toExclusive, paidRepairIds, cancellationToken);
            List<RevenueRepair> repairs = repairRows.Select(ticket => new RevenueRepair(ticket.Id,
                ticket.Items.Select(item => new RevenueRepairItem(item.IsCompletedOrCancelled, item.FinalAmount,
                    item.DeliveredToCustomerAt)).ToList())).ToList();

            List<RevenuePayment> payments = await _inputs.ReadPaymentsAsync(
                orders.Select(row => row.Id).ToList(), repairs.Select(row => row.Id).ToList(), cancellationToken);
            payments.AddRange(inPeriodPayments.Where(row => row.Type == "REPAIR" || !row.CompletedAt.HasValue
                    || !ReportingPaymentRefundAdapter.GetPaymentSourceId(row).HasValue)
                .Select(ReportingRevenueInputs.ToRevenuePayment));

            Dictionary<Guid, Guid> returnOrders = await ReportingRefundStatisticsAdapter.ReadReturnOrdersAsync(
                _afterSale, succeeded, cancellationToken);
            List<CashFlowRefund> refunds = succeeded.Select(row => new CashFlowRefund(row.Id, row.Type,
                ReportingRefundStatisticsAdapter.GetVerifiedOrderId(row, returnOrders), row.ReturnTicketId,
                row.Amount, row.CompletedAt)).ToList();
            return new RevenueSourceData(orders, repairs, payments, refunds);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new RevenueSourceUnavailableException(exception);
        }
    }
}

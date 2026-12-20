using MediatR;
using ReportingModule.Application.Ports;
using ReportingModule.Domain.Rules;
using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Application.UseCases.Reports.GetOrderStatistics;

internal sealed class GetOrderStatistics_UCHandler
    : IRequestHandler<GetOrderStatistics_UCInput, GetOrderStatistics_UCOutput>
{
    private readonly IOrderStatisticsSource _source;
    private readonly IOrderStatisticsPayments _payments;

    public GetOrderStatistics_UCHandler(IOrderStatisticsSource source, IOrderStatisticsPayments payments)
    {
        _source = source;
        _payments = payments;
    }

    public async Task<GetOrderStatistics_UCOutput> Handle(GetOrderStatistics_UCInput request,
        CancellationToken cancellationToken)
    {
        ReportPeriod period = new ReportPeriod(ReportPeriod.ParseDate(request.FromDate),
            ReportPeriod.ParseDate(request.ToDate));
        List<StatisticsOrder> rows = await _source.ReadOrdersAsync(period.FromInclusive, period.ToExclusive,
            cancellationToken);
        List<StatisticsOrder> orders = OrderStatisticsRules.SelectOrders(rows, period);
        List<Guid> deliveredOrderIds = OrderStatisticsRules.SelectDeliveredOrderIds(orders);

        List<SuccessfulOrderPayment> payments = [];
        if (deliveredOrderIds.Count > 0)
        {
            payments = await _payments.ReadSuccessfulPaymentsAsync(deliveredOrderIds, cancellationToken);
        }

        OrderStatisticsTotals totals = OrderStatisticsRules.Calculate(orders, payments);
        return new GetOrderStatistics_UCOutput(totals.TotalOrders, totals.OrdersByStatus, totals.PendingOrderValue,
            totals.DeliveredAndPaidOrderCount);
    }
}

using OrderingModule.Contracts;
using ReportingModule.Application.Ports;
using ReportingModule.Domain.ValueObjects;

namespace TechSalesBE.WebAPI.Integration;

internal sealed class ReportingOrdersAdapter : IOrderStatisticsSource
{
    private readonly IOrderReportingQuery _orders;

    public ReportingOrdersAdapter(IOrderReportingQuery orders)
    {
        _orders = orders;
    }

    public async Task<List<StatisticsOrder>> ReadOrdersAsync(DateTimeOffset fromInclusive, DateTimeOffset toExclusive,
        CancellationToken cancellationToken)
    {
        List<OrderReportingRow> rows = await _orders.GetCreatedInPeriodAsync(fromInclusive, toExclusive, cancellationToken);

        return rows.Select(row => new StatisticsOrder(row.Id, Enum.Parse<ReportOrderStatus>(row.Status), row.TotalAmount,
            row.CreatedAt)).ToList();
    }
}

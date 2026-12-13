using MediatR;
using ReportingModule.Application.Ports;
using ReportingModule.Domain.Rules;
using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Application.UseCases.Reports.GetRefundStatistics;

internal sealed class GetRefundStatistics_UCHandler : IRequestHandler<GetRefundStatistics_UCInput, GetRefundStatistics_UCOutput>
{
    private readonly IRefundStatisticsSource _source;

    public GetRefundStatistics_UCHandler(IRefundStatisticsSource source)
    {
        _source = source;
    }

    public async Task<GetRefundStatistics_UCOutput> Handle(GetRefundStatistics_UCInput request,
        CancellationToken cancellationToken)
    {
        ReportPeriod period = new ReportPeriod(ReportPeriod.ParseDate(request.FromDate),
            ReportPeriod.ParseDate(request.ToDate));
        RefundStatisticsSourceData source = await _source.ReadAsync(period.FromInclusive, period.ToExclusive,
            cancellationToken);
        RefundStatisticsTotals totals = RefundStatisticsRules.Calculate(source, period);
        return new GetRefundStatistics_UCOutput(totals.SuccessfulReturnRefundAmount, totals.CancelledOrderRefundAmount,
            totals.TotalSuccessfulRefundAmount, totals.RecognizedRevenueRefundAmount, totals.PendingRefundAmount,
            totals.SuccessfulRefundsInPeriod, totals.NonSuccessfulRefundsCreatedInPeriod);
    }
}

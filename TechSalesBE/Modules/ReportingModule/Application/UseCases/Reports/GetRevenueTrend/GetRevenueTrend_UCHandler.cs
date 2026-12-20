using MediatR;
using Microsoft.Extensions.Logging;
using ReportingModule.Application.Ports;
using ReportingModule.Domain.Rules;
using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Application.UseCases.Reports.GetRevenueTrend;

internal sealed class GetRevenueTrend_UCHandler : IRequestHandler<GetRevenueTrend_UCInput, GetRevenueTrend_UCOutput>
{
    private readonly IRevenueSource _source;
    private readonly ILogger<GetRevenueTrend_UCHandler> _logger;

    public GetRevenueTrend_UCHandler(IRevenueSource source, ILogger<GetRevenueTrend_UCHandler> logger)
    {
        _source = source;
        _logger = logger;
    }

    public async Task<GetRevenueTrend_UCOutput> Handle(GetRevenueTrend_UCInput request,
        CancellationToken cancellationToken)
    {
        DateOnly from = ReportPeriod.ParseDate(request.FromDate);
        DateOnly to = ReportPeriod.ParseDate(request.ToDate);
        ReportPeriod period = new ReportPeriod(from, to);
        RevenueSourceData data = await _source.ReadAsync(period.FromInclusive, period.ToExclusive, cancellationToken);
        RecognizedRevenue revenue = RevenueRecognitionRules.Recognize(data, period);
        foreach (RevenuePayment payment in revenue.DuplicatePayments)
        {
            _logger.LogWarning("Đối soát thanh toán thành công trùng nguồn. PaymentId: {PaymentId}, loại: {PaymentType}, nguồn: {SourceId}.",
                payment.Id, payment.Type, payment.SourceId);
        }

        RevenueGrouping grouping = request.GroupBy switch
        {
            "MONTH" => RevenueGrouping.Month,
            "YEAR" => RevenueGrouping.Year,
            _ => RevenueGrouping.Day
        };
        return new GetRevenueTrend_UCOutput(RevenueTrendRules.Group(revenue, from, to, grouping));
    }
}

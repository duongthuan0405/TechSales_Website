using MediatR;
using Microsoft.Extensions.Logging;
using ReportingModule.Application.Ports;
using ReportingModule.Domain.Rules;
using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Application.UseCases.Reports.GetReportOverview;

internal sealed class GetReportOverview_UCHandler : IRequestHandler<GetReportOverview_UCInput, GetReportOverview_UCOutput>
{
    private readonly IRevenueSource _source;
    private readonly ILogger<GetReportOverview_UCHandler> _logger;

    public GetReportOverview_UCHandler(IRevenueSource source, ILogger<GetReportOverview_UCHandler> logger)
    {
        _source = source;
        _logger = logger;
    }

    public async Task<GetReportOverview_UCOutput> Handle(GetReportOverview_UCInput request,
        CancellationToken cancellationToken)
    {
        ReportPeriod period = new ReportPeriod(ReportPeriod.ParseDate(request.FromDate),
            ReportPeriod.ParseDate(request.ToDate));
        RevenueSourceData data = await _source.ReadAsync(period.FromInclusive, period.ToExclusive, cancellationToken);
        RecognizedRevenue revenue = RevenueRecognitionRules.Recognize(data, period);
        foreach (RevenuePayment payment in revenue.DuplicatePayments)
        {
            _logger.LogWarning("Đối soát thanh toán thành công trùng nguồn. PaymentId: {PaymentId}, loại: {PaymentType}, nguồn: {SourceId}.",
                payment.Id, payment.Type, payment.SourceId);
        }

        long sales = revenue.Sales.Sum(entry => entry.Amount);
        long repairs = revenue.Repairs.Sum(entry => entry.Amount);
        long gross = checked(sales + repairs);
        long refunds = revenue.Refunds.Sum(entry => entry.Amount);
        return new GetReportOverview_UCOutput(sales, repairs, gross, refunds, gross - refunds,
            revenue.Sales.Count(entry => entry.Amount > 0), revenue.Repairs.Count);
    }
}

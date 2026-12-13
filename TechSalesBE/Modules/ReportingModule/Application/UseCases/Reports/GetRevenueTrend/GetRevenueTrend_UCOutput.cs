using ReportingModule.Domain.Rules;

namespace ReportingModule.Application.UseCases.Reports.GetRevenueTrend;

internal sealed record GetRevenueTrend_UCOutput(List<RevenueTrendPeriod> Periods);

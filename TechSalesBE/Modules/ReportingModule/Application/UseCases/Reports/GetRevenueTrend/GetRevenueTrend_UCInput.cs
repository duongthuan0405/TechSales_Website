using MediatR;

namespace ReportingModule.Application.UseCases.Reports.GetRevenueTrend;

internal sealed record GetRevenueTrend_UCInput(string? FromDate, string? ToDate, string? GroupBy)
    : IRequest<GetRevenueTrend_UCOutput>;

using MediatR;

namespace ReportingModule.Application.UseCases.Reports.GetCashFlowStatistics;

internal sealed record GetCashFlowStatistics_UCInput(string? FromDate, string? ToDate)
    : IRequest<GetCashFlowStatistics_UCOutput>;

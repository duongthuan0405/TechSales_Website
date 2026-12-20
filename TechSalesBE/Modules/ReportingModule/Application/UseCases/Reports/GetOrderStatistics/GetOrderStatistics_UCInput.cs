using MediatR;

namespace ReportingModule.Application.UseCases.Reports.GetOrderStatistics;

internal sealed record GetOrderStatistics_UCInput(string? FromDate, string? ToDate)
    : IRequest<GetOrderStatistics_UCOutput>;

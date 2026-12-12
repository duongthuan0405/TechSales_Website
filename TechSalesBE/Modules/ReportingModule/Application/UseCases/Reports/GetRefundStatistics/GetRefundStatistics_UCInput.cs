using MediatR;

namespace ReportingModule.Application.UseCases.Reports.GetRefundStatistics;

internal sealed record GetRefundStatistics_UCInput(string? FromDate, string? ToDate)
    : IRequest<GetRefundStatistics_UCOutput>;

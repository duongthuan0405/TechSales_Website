using MediatR;

namespace ReportingModule.Application.UseCases.Reports.GetReportOverview;

internal sealed record GetReportOverview_UCInput(string? FromDate, string? ToDate) : IRequest<GetReportOverview_UCOutput>;

using MediatR;

namespace ReportingModule.Application.UseCases.Reports.GetTopSellingProducts;

internal sealed record GetTopSellingProducts_UCInput(string? FromDate, string? ToDate, int Top)
    : IRequest<GetTopSellingProducts_UCOutput>;

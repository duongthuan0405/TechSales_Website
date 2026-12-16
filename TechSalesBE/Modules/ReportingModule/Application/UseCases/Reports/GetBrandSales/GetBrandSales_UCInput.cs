using MediatR;

namespace ReportingModule.Application.UseCases.Reports.GetBrandSales;

internal sealed record GetBrandSales_UCInput(string? FromDate, string? ToDate) : IRequest<GetBrandSales_UCOutput>;

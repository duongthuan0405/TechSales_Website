using MediatR;

namespace ReportingModule.Application.UseCases.Reports.GetCategorySales;

internal sealed record GetCategorySales_UCInput(string? FromDate, string? ToDate) : IRequest<GetCategorySales_UCOutput>;

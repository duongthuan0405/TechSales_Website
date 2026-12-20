using MediatR;
using ReportingModule.Application.Messages;
using ReportingModule.Application.Ports;
using ReportingModule.Domain.Rules;
using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Application.UseCases.Reports.GetTopSellingProducts;

internal sealed class GetTopSellingProducts_UCHandler
    : IRequestHandler<GetTopSellingProducts_UCInput, GetTopSellingProducts_UCOutput>
{
    private readonly IProductSalesSource _sales;
    private readonly IReportingProductNames _names;

    public GetTopSellingProducts_UCHandler(IProductSalesSource sales, IReportingProductNames names)
    {
        _sales = sales;
        _names = names;
    }

    public async Task<GetTopSellingProducts_UCOutput> Handle(GetTopSellingProducts_UCInput request,
        CancellationToken cancellationToken)
    {
        ReportPeriod period = new ReportPeriod(ReportPeriod.ParseDate(request.FromDate),
            ReportPeriod.ParseDate(request.ToDate));
        ProductSalesSourceData data = await _sales.ReadAsync(period.FromInclusive, period.ToExclusive, cancellationToken);
        List<ProductSalesAmount> ranked = ProductSalesRules.Calculate(data, period)
            .OrderByDescending(product => product.QuantitySold).ThenBy(product => product.ProductId)
            .Take(request.Top).ToList();
        if (ranked.Count == 0)
        {
            return new GetTopSellingProducts_UCOutput([]);
        }

        List<ReportingProductName> names = await _names.ReadAsync(ranked.Select(product => product.ProductId).ToList(),
            cancellationToken);
        Dictionary<Guid, ReportingProductName> namesById = RevenueRecognitionRules.Index(names, product => product.ProductId);
        List<TopSellingProduct> products = ranked.Select(product =>
        {
            string? name = namesById.GetValueOrDefault(product.ProductId)?.Name;
            return new TopSellingProduct(product.ProductId, string.IsNullOrWhiteSpace(name) ? ResponseMessage.UnknownProduct : name,
                product.QuantitySold, product.GoodsSalesBeforeRefund);
        }).ToList();
        return new GetTopSellingProducts_UCOutput(products);
    }
}

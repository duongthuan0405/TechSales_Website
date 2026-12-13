using MediatR;
using ReportingModule.Application.Messages;
using ReportingModule.Application.Ports;
using ReportingModule.Domain.Rules;
using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Application.UseCases.Reports.GetBrandSales;

internal sealed class GetBrandSales_UCHandler : IRequestHandler<GetBrandSales_UCInput, GetBrandSales_UCOutput>
{
    private readonly IProductSalesSource _sales;
    private readonly IReportingProductBrands _brands;

    public GetBrandSales_UCHandler(IProductSalesSource sales, IReportingProductBrands brands)
    {
        _sales = sales;
        _brands = brands;
    }

    public async Task<GetBrandSales_UCOutput> Handle(GetBrandSales_UCInput request,
        CancellationToken cancellationToken)
    {
        ReportPeriod period = new ReportPeriod(ReportPeriod.ParseDate(request.FromDate),
            ReportPeriod.ParseDate(request.ToDate));
        ProductSalesSourceData data = await _sales.ReadAsync(period.FromInclusive, period.ToExclusive, cancellationToken);
        List<ProductSalesLineAmount> lines = ProductSalesRules.CalculateLines(data, period);
        List<Guid> missingBrand = lines.Where(row => !row.Line.BrandIdAtSale.HasValue)
            .Select(row => row.Line.ProductId).Distinct().ToList();

        List<ReportingProductBrand> brands = [];
        if (missingBrand.Count > 0)
        {
            brands = await _brands.ReadBrandsAsync(missingBrand, cancellationToken);
        }

        List<BrandSalesItem> items = BrandSalesRules.Calculate(lines, brands)
            .Select(row => new BrandSalesItem(row.Id, row.Name ?? ResponseMessage.UnknownProduct,
                row.QuantitySold, row.GoodsSalesBeforeRefund, row.SharePercentage))
            .ToList();
        return new GetBrandSales_UCOutput(items);
    }
}

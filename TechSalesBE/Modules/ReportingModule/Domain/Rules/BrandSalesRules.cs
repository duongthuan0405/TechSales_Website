using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Domain.Rules;

internal static class BrandSalesRules
{
    internal static List<ClassifiedSalesAmount> Calculate(List<ProductSalesLineAmount> lines,
        List<ReportingProductBrand> brands)
    {
        Dictionary<Guid, ReportingProductBrand> byProduct = RevenueRecognitionRules.Index(brands, row => row.ProductId);
        return ClassifiedSalesRules.Calculate(lines, line =>
        {
            ReportingProductBrand? brand = byProduct.GetValueOrDefault(line.ProductId);
            return line.BrandIdAtSale.HasValue
                ? (line.BrandIdAtSale, line.BrandNameAtSale)
                : (brand?.BrandId, brand?.Name);
        });
    }
}

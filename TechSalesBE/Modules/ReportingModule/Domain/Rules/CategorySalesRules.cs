using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Domain.Rules;

internal static class CategorySalesRules
{
    internal static List<ClassifiedSalesAmount> Calculate(List<ProductSalesLineAmount> lines,
        List<ReportingProductCategory> categories)
    {
        Dictionary<Guid, ReportingProductCategory> byProduct = RevenueRecognitionRules.Index(categories, row => row.ProductId);
        return ClassifiedSalesRules.Calculate(lines, line =>
        {
            ReportingProductCategory? category = byProduct.GetValueOrDefault(line.ProductId);
            return line.CategoryIdAtSale.HasValue
                ? (line.CategoryIdAtSale, line.CategoryNameAtSale)
                : (category?.CategoryId, category?.Name);
        });
    }
}

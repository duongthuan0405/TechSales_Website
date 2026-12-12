using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Domain.Rules;

internal static class CategorySalesRules
{
    internal static List<CategorySalesAmount> Calculate(List<ProductSalesLineAmount> lines,
        List<ReportingProductCategory> categories)
    {
        Dictionary<Guid, ReportingProductCategory> byProduct = RevenueRecognitionRules.Index(categories, row => row.ProductId);
        long total = lines.Sum(line => line.GoodsSalesBeforeRefund);

        return lines.Select(line =>
            {
                var category = byProduct.GetValueOrDefault(line.Line.ProductId);
                Guid? id = line.Line.CategoryIdAtSale ?? category?.CategoryId;
                string? name = line.Line.CategoryIdAtSale.HasValue
                    ? line.Line.CategoryNameAtSale
                    : category?.Name;
                return new ClassifiedLine(line, id, id.HasValue ? name : null);
            })
            .GroupBy(row => row.CategoryId)
            .Select(group =>
            {
                long amount = group.Sum(row => row.Amount.GoodsSalesBeforeRefund);
                string? name = group.Select(row => row.Name).Where(name => !string.IsNullOrWhiteSpace(name))
                    .OrderBy(name => name, StringComparer.Ordinal).FirstOrDefault();
                return new CategorySalesAmount(group.Key, name, group.Sum(row => (long)row.Amount.Line.Quantity),
                    amount, ProductSalesRules.SharePercentage(amount, total));
            })
            .OrderByDescending(row => row.GoodsSalesBeforeRefund).ThenBy(row => row.CategoryId)
            .ToList();
    }

    private sealed record ClassifiedLine(ProductSalesLineAmount Amount, Guid? CategoryId, string? Name);
}

internal sealed record CategorySalesAmount(Guid? CategoryId, string? Name, long QuantitySold,
    long GoodsSalesBeforeRefund, decimal SharePercentage);

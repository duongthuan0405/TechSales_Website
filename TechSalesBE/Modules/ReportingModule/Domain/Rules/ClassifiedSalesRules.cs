using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Domain.Rules;

internal static class ClassifiedSalesRules
{
    internal static List<ClassifiedSalesAmount> Calculate(List<ProductSalesLineAmount> lines,
        Func<ProductSalesLine, (Guid? Id, string? Name)> classify)
    {
        long total = lines.Sum(line => line.GoodsSalesBeforeRefund);
        return lines.Select(line =>
            {
                (Guid? id, string? name) = classify(line.Line);
                return new ClassifiedLine(line, id, id.HasValue ? name : null);
            })
            .GroupBy(row => row.Id)
            .Select(group =>
            {
                long amount = group.Sum(row => row.Amount.GoodsSalesBeforeRefund);
                string? name = group.Select(row => row.Name).Where(name => !string.IsNullOrWhiteSpace(name))
                    .OrderBy(name => name, StringComparer.Ordinal).FirstOrDefault();
                return new ClassifiedSalesAmount(group.Key, name, group.Sum(row => (long)row.Amount.Line.Quantity),
                    amount, ProductSalesRules.SharePercentage(amount, total));
            })
            .OrderByDescending(row => row.GoodsSalesBeforeRefund).ThenBy(row => row.Id)
            .ToList();
    }

    private sealed record ClassifiedLine(ProductSalesLineAmount Amount, Guid? Id, string? Name);
}

internal sealed record ClassifiedSalesAmount(Guid? Id, string? Name, long QuantitySold,
    long GoodsSalesBeforeRefund, decimal SharePercentage);

using System.Numerics;
using ReportingModule.Domain.Exceptions;
using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Domain.Rules;

internal static class ProductSalesRules
{
    internal static List<ProductSalesAmount> Calculate(ProductSalesSourceData source, ReportPeriod period)
    {
        return CalculateLines(source, period).GroupBy(row => row.Line.ProductId)
            .Select(group => new ProductSalesAmount(group.Key, group.Sum(row => (long)row.Line.Quantity),
                group.Sum(row => row.GoodsSalesBeforeRefund)))
            .ToList();
    }

    internal static List<ProductSalesLineAmount> CalculateLines(ProductSalesSourceData source, ReportPeriod period)
    {
        Dictionary<Guid, ProductSalesOrder> orders = RevenueRecognitionRules.Index(source.Orders, order => order.Order.Id);
        RevenueSourceData revenueSource = new RevenueSourceData(orders.Values.Select(order => order.Order).ToList(),
            [], source.Payments, []);
        RecognizedRevenue revenue = RevenueRecognitionRules.Recognize(revenueSource, period);

        return revenue.Sales.SelectMany(entry => Allocate(orders[entry.SourceId]))
            .ToList();
    }

    internal static decimal SharePercentage(long amount, long total)
    {
        return total == 0 ? 0 : Math.Round(100m * amount / total, 1, MidpointRounding.AwayFromZero);
    }

    private static List<ProductSalesLineAmount> Allocate(ProductSalesOrder order)
    {
        if (order.Lines.Count == 0 || order.Lines.Any(line => line.ProductId == Guid.Empty
            || line.Quantity <= 0 || line.UnitSalePrice < 0))
        {
            throw RevenueRecognitionRules.InvalidData();
        }

        List<ProductSalesLine> lines = RevenueRecognitionRules.Index(order.Lines, line => line.Id).Values.ToList();
        List<GoodsLine> gross = lines.Select(line => new GoodsLine(line, checked(line.UnitSalePrice * line.Quantity)))
            .ToList();

        if (gross.All(row => row.Line.GoodsAmountAfterDiscount.HasValue))
        {
            if (gross.Any(row => row.Line.GoodsAmountAfterDiscount < 0 || row.Line.GoodsAmountAfterDiscount > row.Gross))
            {
                throw RevenueRecognitionRules.InvalidData();
            }

            return gross.Select(row => ToAmount(row.Line, row.Line.GoodsAmountAfterDiscount!.Value)).ToList();
        }

        long total = gross.Sum(row => row.Gross);
        if (gross.Any(row => row.Line.GoodsAmountAfterDiscount.HasValue) || !order.GoodsDiscountAmount.HasValue)
        {
            throw RevenueRecognitionRules.InvalidData(DomainExceptionMessage.MissingGoodsDiscount);
        }

        if (order.GoodsDiscountAmount.Value < 0 || order.GoodsDiscountAmount.Value > total)
        {
            throw RevenueRecognitionRules.InvalidData();
        }

        long discount = order.GoodsDiscountAmount.Value;
        if (discount == 0)
        {
            return gross.Select(row => ToAmount(row.Line, row.Gross)).ToList();
        }

        List<AllocatedLine> allocations = [];
        foreach (GoodsLine row in gross)
        {
            BigInteger share = BigInteger.DivRem((BigInteger)row.Gross * discount, total, out BigInteger fraction);
            allocations.Add(new AllocatedLine(row, (long)share, (long)fraction));
        }

        long remainder = discount - allocations.Sum(row => row.Discount);
        return allocations.OrderByDescending(row => row.Fraction).ThenBy(row => row.Line.Line.Id)
            .Select((row, index) => ToAmount(row.Line.Line, row.Line.Gross - row.Discount - (index < remainder ? 1 : 0)))
            .ToList();
    }

    private static ProductSalesLineAmount ToAmount(ProductSalesLine line, long amount)
    {
        return new ProductSalesLineAmount(line, amount);
    }

    private sealed record GoodsLine(ProductSalesLine Line, long Gross);
    private sealed record AllocatedLine(GoodsLine Line, long Discount, long Fraction);
}

internal sealed record ProductSalesAmount(Guid ProductId, long QuantitySold, long GoodsSalesBeforeRefund);
internal sealed record ProductSalesLineAmount(ProductSalesLine Line, long GoodsSalesBeforeRefund);

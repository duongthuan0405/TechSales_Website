using MediatR;
using ReportingModule.Application.Messages;
using ReportingModule.Application.Ports;
using ReportingModule.Domain.Rules;
using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Application.UseCases.Reports.GetCategorySales;

internal sealed class GetCategorySales_UCHandler : IRequestHandler<GetCategorySales_UCInput, GetCategorySales_UCOutput>
{
    private readonly IProductSalesSource _sales;
    private readonly IReportingProductCategories _categories;

    public GetCategorySales_UCHandler(IProductSalesSource sales, IReportingProductCategories categories)
    {
        _sales = sales;
        _categories = categories;
    }

    public async Task<GetCategorySales_UCOutput> Handle(GetCategorySales_UCInput request,
        CancellationToken cancellationToken)
    {
        ReportPeriod period = new ReportPeriod(ReportPeriod.ParseDate(request.FromDate),
            ReportPeriod.ParseDate(request.ToDate));
        ProductSalesSourceData data = await _sales.ReadAsync(period.FromInclusive, period.ToExclusive, cancellationToken);
        List<ProductSalesLineAmount> lines = ProductSalesRules.CalculateLines(data, period);
        List<Guid> missingCategory = lines.Where(row => !row.Line.CategoryIdAtSale.HasValue)
            .Select(row => row.Line.ProductId).Distinct().ToList();

        List<ReportingProductCategory> categories = [];
        if (missingCategory.Count > 0)
        {
            categories = await _categories.ReadCategoriesAsync(missingCategory, cancellationToken);
        }

        List<CategorySalesItem> items = CategorySalesRules.Calculate(lines, categories)
            .Select(row => new CategorySalesItem(row.CategoryId, row.Name ?? ResponseMessage.UnknownProduct,
                row.QuantitySold, row.GoodsSalesBeforeRefund, row.SharePercentage))
            .ToList();
        return new GetCategorySales_UCOutput(items);
    }
}

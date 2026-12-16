namespace ReportingModule.Application.UseCases.Reports.GetCategorySales;

internal sealed record GetCategorySales_UCOutput(List<CategorySalesItem> Categories);
internal sealed record CategorySalesItem(Guid? CategoryId, string Name, long QuantitySold, long GoodsSalesBeforeRefund,
    decimal SharePercentage);

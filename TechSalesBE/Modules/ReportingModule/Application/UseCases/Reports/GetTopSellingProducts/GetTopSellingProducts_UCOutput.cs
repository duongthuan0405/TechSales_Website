namespace ReportingModule.Application.UseCases.Reports.GetTopSellingProducts;

internal sealed record GetTopSellingProducts_UCOutput(List<TopSellingProduct> Products);
internal sealed record TopSellingProduct(Guid ProductId, string Name, long QuantitySold, long GoodsSalesBeforeRefund);

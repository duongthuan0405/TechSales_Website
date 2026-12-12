namespace ReportingModule.Application.UseCases.Reports.GetBrandSales;

internal sealed record GetBrandSales_UCOutput(List<BrandSalesItem> Brands);
internal sealed record BrandSalesItem(Guid? BrandId, string BrandName, long QuantitySold, long GoodsSalesBeforeRefund,
    decimal SharePercentage);

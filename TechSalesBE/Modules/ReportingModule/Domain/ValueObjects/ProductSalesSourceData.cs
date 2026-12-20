namespace ReportingModule.Domain.ValueObjects;

public sealed record ProductSalesSourceData(List<ProductSalesOrder> Orders, List<RevenuePayment> Payments);

public sealed record ProductSalesOrder(RevenueOrder Order, List<ProductSalesLine> Lines, long? GoodsDiscountAmount);

public sealed record ProductSalesLine(Guid Id, Guid ProductId, long UnitSalePrice, int Quantity,
    long? GoodsAmountAfterDiscount, Guid? CategoryIdAtSale = null, string? CategoryNameAtSale = null,
    Guid? BrandIdAtSale = null, string? BrandNameAtSale = null);

public sealed record ReportingProductName(Guid ProductId, string? Name);
public sealed record ReportingProductCategory(Guid ProductId, Guid? CategoryId, string? Name);
public sealed record ReportingProductBrand(Guid ProductId, Guid? BrandId, string? Name);

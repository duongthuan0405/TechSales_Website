namespace ReportingModule.Domain.ValueObjects;

public sealed record ProductSalesSourceData(List<ProductSalesOrder> Orders, List<RevenuePayment> Payments);

public sealed record ProductSalesOrder(RevenueOrder Order, List<ProductSalesLine> Lines, long? GoodsDiscountAmount);

public sealed record ProductSalesLine(Guid Id, Guid ProductId, long UnitSalePrice, int Quantity,
    long? GoodsAmountAfterDiscount);

public sealed record ReportingProductName(Guid ProductId, string? Name);

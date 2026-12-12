using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Application.Ports;

public interface IProductSalesSource
{
    // Đọc đơn có khả năng ghi nhận trong kỳ, toàn bộ dòng hàng và mọi Payment ORDER SUCCESS liên quan.
    // Cung cấp tiền sau giảm cho toàn bộ dòng hoặc giảm giá hàng riêng ở cấp đơn.
    Task<ProductSalesSourceData> ReadAsync(DateTimeOffset fromInclusive, DateTimeOffset toExclusive,
        CancellationToken cancellationToken);
}

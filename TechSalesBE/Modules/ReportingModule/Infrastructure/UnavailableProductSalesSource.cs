using ReportingModule.Application.Exceptions;
using ReportingModule.Application.Ports;
using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Infrastructure;

internal sealed class UnavailableProductSalesSource : IProductSalesSource
{
    public Task<ProductSalesSourceData> ReadAsync(DateTimeOffset fromInclusive, DateTimeOffset toExclusive,
        CancellationToken cancellationToken)
    {
        // Chờ Ordering cung cấp DeliveredAt thật và tiền dòng sau giảm hoặc giảm riêng phần hàng.
        // Chờ PaymentRefund cung cấp Amount và mốc thành công của Payment ORDER.
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromException<ProductSalesSourceData>(new ProductSalesSourceUnavailableException());
    }
}

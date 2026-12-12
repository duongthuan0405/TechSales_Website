using ReportingModule.Application.Exceptions;
using ReportingModule.Application.Ports;
using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Infrastructure;

internal sealed class UnavailableProductSalesSource : IProductSalesSource
{
    public Task<ProductSalesSourceData> ReadAsync(DateTimeOffset fromInclusive, DateTimeOffset toExclusive,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromException<ProductSalesSourceData>(new ProductSalesSourceUnavailableException());
    }
}

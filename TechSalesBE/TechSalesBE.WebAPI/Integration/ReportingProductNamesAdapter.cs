using CatalogModule.Contracts;
using ReportingModule.Application.Exceptions;
using ReportingModule.Application.Ports;
using ReportingModule.Domain.ValueObjects;

namespace TechSalesBE.WebAPI.Integration;

internal sealed class ReportingProductNamesAdapter : IReportingProductNames
{
    private readonly IProductCatalog _catalog;

    public ReportingProductNamesAdapter(IProductCatalog catalog)
    {
        _catalog = catalog;
    }

    public async Task<List<ReportingProductName>> ReadAsync(List<Guid> productIds, CancellationToken cancellationToken)
    {
        try
        {
            List<CatalogProduct> products = await _catalog.GetProductsAsync(productIds, cancellationToken);
            return products.Select(product => new ReportingProductName(product.Id, product.Name)).ToList();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new ProductSalesSourceUnavailableException(exception);
        }
    }
}

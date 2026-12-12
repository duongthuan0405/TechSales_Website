using CatalogModule.Contracts;
using ReportingModule.Application.Exceptions;
using ReportingModule.Application.Ports;
using ReportingModule.Domain.ValueObjects;

namespace TechSalesBE.WebAPI.Integration;

internal sealed class ReportingProductCatalogAdapter : IReportingProductNames, IReportingProductCategories
{
    private readonly IProductCatalog _catalog;

    public ReportingProductCatalogAdapter(IProductCatalog catalog)
    {
        _catalog = catalog;
    }

    public async Task<List<ReportingProductName>> ReadAsync(List<Guid> productIds, CancellationToken cancellationToken)
    {
        List<CatalogProduct> products = await ReadProductsAsync(productIds, cancellationToken);
        return products.Select(product => new ReportingProductName(product.Id, product.Name)).ToList();
    }

    public async Task<List<ReportingProductCategory>> ReadCategoriesAsync(List<Guid> productIds,
        CancellationToken cancellationToken)
    {
        List<CatalogProduct> products = await ReadProductsAsync(productIds, cancellationToken);
        return products.Select(product => new ReportingProductCategory(product.Id, product.CategoryId, product.CategoryName))
            .ToList();
    }

    private async Task<List<CatalogProduct>> ReadProductsAsync(List<Guid> productIds, CancellationToken cancellationToken)
    {
        try
        {
            return await _catalog.GetProductsAsync(productIds, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new ProductSalesSourceUnavailableException(exception);
        }
    }
}

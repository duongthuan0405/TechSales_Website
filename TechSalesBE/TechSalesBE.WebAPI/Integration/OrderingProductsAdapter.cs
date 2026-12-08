using OrderingModule.Application.Ports;
using CatalogModule.Contracts;
namespace TechSalesBE.WebAPI.Integration;
internal sealed class OrderingProductsAdapter : IOrderingProducts
{
    private readonly IProductCatalog _catalog;
    public OrderingProductsAdapter(IProductCatalog catalog)
    {
        _catalog = catalog;
    }
    public async Task<List<OrderingProduct>> GetProductsAsync(List<Guid> productIds, CancellationToken cancellationToken)
    {
        var rows = await _catalog.GetProductsAsync(productIds, cancellationToken);
        return rows.Select(row => new OrderingProduct(row.Id, row.Price, row.Status)).ToList();
    }
}

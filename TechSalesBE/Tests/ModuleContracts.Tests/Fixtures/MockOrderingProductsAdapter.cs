using OrderingModule.Application.Ports;

namespace TechSalesBE.WebAPI.Integration;

internal sealed class MockOrderingProductsAdapter : IOrderingProducts
{
    private readonly OrderingCheckoutMockData _data;

    public MockOrderingProductsAdapter(OrderingCheckoutMockData data)
    {
        _data = data;
    }

    public Task<List<OrderingProduct>> GetProductsAsync(List<Guid> productIds, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // TODO: Ghép contract Catalog; giữ mock sản phẩm hợp lệ/ngừng bán/chưa có giá/không tồn tại.
        lock (_data.SyncRoot)
        {
            List<OrderingProduct> result = productIds.Where(id => _data.Products.ContainsKey(id))
                .Select(id => _data.Products[id]).ToList();
            return Task.FromResult(result);
        }
    }
}

namespace OrderingModule.Application.Ports;

public interface IOrderingProducts
{
    Task<List<OrderingProduct>> GetProductsAsync(List<Guid> productIds, CancellationToken cancellationToken);
}

public sealed record OrderingProduct(Guid ProductId, long? Price, string Status);

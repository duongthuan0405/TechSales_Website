namespace OrderingModule.Contracts;

public interface IOrderSerialSales
{
    // Return all matching sales, including non-delivered orders; the consumer determines current ownership.
    Task<List<OrderSerialSaleSnapshot>> GetAsync(string serialNumber, Guid? productId,
        CancellationToken cancellationToken = default);
}

public sealed record OrderSerialSaleSnapshot(Guid OrderId, Guid CustomerId, Guid ProductId,
    string SerialNumber, string OrderStatus, DateTimeOffset OrderedAt);

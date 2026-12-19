namespace OrderingModule.Contracts;

public interface IOrderWorkCounts
{
    Task<OrderWorkCounts> GetAsync(CancellationToken cancellationToken = default);
}

public sealed record OrderWorkCounts(int Pending, int Approved, int Shipping);

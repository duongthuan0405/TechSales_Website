namespace OrderingModule.Contracts;

public interface IOrderCancellationQuery
{
    Task<bool> IsCancelledAsync(Guid orderId, CancellationToken cancellationToken = default);
}

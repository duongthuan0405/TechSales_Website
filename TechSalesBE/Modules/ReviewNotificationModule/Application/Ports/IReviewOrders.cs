namespace ReviewNotificationModule.Application.Ports;

public interface IReviewOrders
{
    Task<bool> HasDeliveredProductAsync(Guid userId, Guid productId, CancellationToken cancellationToken);
}

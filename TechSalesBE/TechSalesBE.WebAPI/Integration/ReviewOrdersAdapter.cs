using ReviewNotificationModule.Application.Ports;
using OrderingModule.Contracts;
namespace TechSalesBE.WebAPI.Integration;
internal sealed class ReviewOrdersAdapter : IReviewOrders
{
    private readonly IOrderReviewEligibility _orders;
    public ReviewOrdersAdapter(IOrderReviewEligibility orders)
    {
        _orders = orders;
    }
    public async Task<bool> HasDeliveredProductAsync(Guid userId, Guid productId, CancellationToken cancellationToken)
    {
        return (await _orders.CheckAsync(userId, productId, cancellationToken)).IsEligible;
    }
}

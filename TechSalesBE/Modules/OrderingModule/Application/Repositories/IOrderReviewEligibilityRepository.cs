using OrderingModule.Domain.Enums;

namespace OrderingModule.Application.Repositories;

internal interface IOrderReviewEligibilityRepository
{
    Task<List<OrderStatus>> GetPurchaseStatusesAsync(
        Guid customerId, Guid productId, CancellationToken cancellationToken);
}

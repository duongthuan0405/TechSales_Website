using OrderingModule.Domain.ValueObjects;

namespace OrderingModule.Application.Repositories;

internal interface IOrderReturnPricingReader
{
    Task<OrderReturnPricing?> GetAsync(Guid orderId, CancellationToken cancellationToken);
}

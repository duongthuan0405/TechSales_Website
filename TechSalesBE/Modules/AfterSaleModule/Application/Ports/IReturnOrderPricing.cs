using AfterSaleModule.Domain.ValueObjects;

namespace AfterSaleModule.Application.Ports;

public interface IReturnOrderPricing
{
    Task<ReturnOrderPricing?> GetAsync(Guid orderId, CancellationToken cancellationToken);
}

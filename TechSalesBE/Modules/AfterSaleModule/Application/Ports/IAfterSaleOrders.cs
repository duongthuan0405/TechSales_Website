using AfterSaleModule.Domain.ValueObjects;

namespace AfterSaleModule.Application.Ports;

public interface IAfterSaleOrders
{
    Task<List<AfterSaleSale>> GetSerialSalesAsync(string serialNumber, Guid? productId, CancellationToken cancellationToken);
}

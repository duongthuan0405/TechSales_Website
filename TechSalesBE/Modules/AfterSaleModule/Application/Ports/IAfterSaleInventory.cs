using AfterSaleModule.Domain.ValueObjects;

namespace AfterSaleModule.Application.Ports;

public interface IAfterSaleInventory
{
    Task<List<AfterSaleUnit>> GetSerialUnitsAsync(string serialNumber, Guid? productId, CancellationToken cancellationToken);
}

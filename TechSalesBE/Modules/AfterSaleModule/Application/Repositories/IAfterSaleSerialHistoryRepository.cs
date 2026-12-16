using AfterSaleModule.Domain.ValueObjects;

namespace AfterSaleModule.Application.Repositories;

internal interface IAfterSaleSerialHistoryRepository
{
    Task<List<AfterSaleCustody>> GetAsync(string serialNumber, List<Guid> productIds, CancellationToken cancellationToken);
}

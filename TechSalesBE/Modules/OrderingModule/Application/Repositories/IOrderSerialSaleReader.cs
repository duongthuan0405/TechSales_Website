using OrderingModule.Domain.ValueObjects;

namespace OrderingModule.Application.Repositories;

internal interface IOrderSerialSaleReader
{
    Task<List<OrderSerialSale>> GetAsync(string serialNumber, Guid? productId, CancellationToken cancellationToken);
}

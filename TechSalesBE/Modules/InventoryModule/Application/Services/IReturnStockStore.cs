using InventoryModule.Domain.ValueObjects;
namespace InventoryModule.Application.Services;
internal interface IReturnStockStore
{
    Task<ReturnStockReceipt> ReceiveAsync(Guid operationId, Guid productId, string serial, string target, CancellationToken cancellationToken);
}

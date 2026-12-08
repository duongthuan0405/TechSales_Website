using InventoryModule.Application.UseCases.ProcessOrderInventory;

namespace InventoryModule.Application.Services;

internal interface IOrderInventoryStore
{
    Task<ProcessOrderInventory_UCOutput> ExecuteAsync(ProcessOrderInventory_UCInput input, CancellationToken cancellationToken);
}

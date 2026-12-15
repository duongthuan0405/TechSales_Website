using InventoryModule.Contracts;

namespace InventoryModule.Application.UseCases.ProcessOrderInventory;

internal sealed record ProcessOrderInventory_UCOutput(List<OrderStockUnit> Units);

using InventoryModule.Contracts;
using MediatR;

namespace InventoryModule.Application.UseCases.ProcessOrderInventory;

internal enum InventoryOperation { Reserve, Allocate, Release, Sell }

internal sealed record ProcessOrderInventory_UCInput(Guid OrderId, InventoryOperation Operation,
    List<OrderStockItem> Items, List<OrderStockUnit> Units) : IRequest<ProcessOrderInventory_UCOutput>;

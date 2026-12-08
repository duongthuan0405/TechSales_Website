using InventoryModule.Application.UseCases.ProcessOrderInventory;
using InventoryModule.Contracts;
using MediatR;

namespace InventoryModule.Application.Services;

internal sealed class OrderInventory : IOrderInventory
{
    private readonly ISender _sender;

    public OrderInventory(ISender sender)
    {
        _sender = sender;
    }

    public async Task ReserveAsync(Guid orderId, List<OrderStockItem> items, CancellationToken cancellationToken = default)
    {
        await _sender.Send(new ProcessOrderInventory_UCInput(orderId, InventoryOperation.Reserve, items, new List<OrderStockUnit>()), cancellationToken);
    }

    public async Task AllocateAsync(Guid orderId, List<OrderStockUnit> units, CancellationToken cancellationToken = default)
    {
        await _sender.Send(new ProcessOrderInventory_UCInput(orderId, InventoryOperation.Allocate, new List<OrderStockItem>(), units), cancellationToken);
    }
    public async Task ReleaseAsync(Guid orderId, CancellationToken cancellationToken = default)
    {
        await _sender.Send(new ProcessOrderInventory_UCInput(orderId, InventoryOperation.Release, new List<OrderStockItem>(), new List<OrderStockUnit>()), cancellationToken);
    }

    public async Task SellAsync(Guid orderId, List<OrderStockUnit> units, CancellationToken cancellationToken = default)
    {
        await _sender.Send(new ProcessOrderInventory_UCInput(orderId, InventoryOperation.Sell, new List<OrderStockItem>(), units), cancellationToken);
    }
}

using InventoryModule.Application.Services;
using MediatR;

namespace InventoryModule.Application.UseCases.ProcessOrderInventory;

internal sealed class ProcessOrderInventory_UCHandler : IRequestHandler<ProcessOrderInventory_UCInput, ProcessOrderInventory_UCOutput>
{
    private readonly IOrderInventoryStore _store;

    public ProcessOrderInventory_UCHandler(IOrderInventoryStore store)
    {
        _store = store;
    }

    public Task<ProcessOrderInventory_UCOutput> Handle(ProcessOrderInventory_UCInput input, CancellationToken cancellationToken)
    {
        return _store.ExecuteAsync(input, cancellationToken);
    }
}

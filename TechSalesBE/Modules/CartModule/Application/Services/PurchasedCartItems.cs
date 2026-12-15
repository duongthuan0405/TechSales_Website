using CartModule.Application.UseCases.RemovePurchasedItems;
using CartModule.Contracts;
using MediatR;

namespace CartModule.Application.Services;

internal sealed class PurchasedCartItems : IPurchasedCartItems
{
    private readonly ISender _sender;

    public PurchasedCartItems(ISender sender)
    {
        _sender = sender;
    }

    public async Task RemoveAsync(Guid customerId, List<PurchasedCartItem> items, CancellationToken cancellationToken = default)
    {
        await _sender.Send(new RemovePurchasedItems_UCInput(customerId, items), cancellationToken);
    }
}

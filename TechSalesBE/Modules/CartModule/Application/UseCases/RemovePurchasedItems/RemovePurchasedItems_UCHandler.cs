using CartModule.Application.Repositories;
using CartModule.Application.Services;
using MediatR;

namespace CartModule.Application.UseCases.RemovePurchasedItems;

internal sealed class RemovePurchasedItems_UCHandler : IRequestHandler<RemovePurchasedItems_UCInput, RemovePurchasedItems_UCOutput>
{
    private readonly ICartRepository _carts;
    private readonly IExecuteAtomically _transaction;

    public RemovePurchasedItems_UCHandler(ICartRepository carts, IExecuteAtomically transaction)
    {
        _carts = carts;
        _transaction = transaction;
    }

    public Task<RemovePurchasedItems_UCOutput> Handle(RemovePurchasedItems_UCInput input, CancellationToken cancellationToken)
    {
        return _transaction.ExecuteAtomicallyAsync(async () =>
        {
            var cart = await _carts.GetByUserIdForUpdateAsync(input.CustomerId, cancellationToken);
            if (cart != null)
            {
                foreach (var group in input.Items.GroupBy(item => item.ProductId))
                {
                    var item = cart.Items.SingleOrDefault(row => row.ProductId == group.Key);
                    if (item == null)
                    {
                        continue;
                    }

                    long purchased = group.Sum(row => (long)row.Quantity);
                    if (purchased >= item.Quantity)
                    {
                        await _carts.RemoveItemAsync(cart.Id, item.ProductId, cancellationToken);
                    }
                    else
                    {
                        item.UpdateQuantity(item.Quantity - (int)purchased, DateTimeOffset.UtcNow);
                        await _carts.UpdateItemAsync(item, cancellationToken);
                    }
                }
            }

            return new RemovePurchasedItems_UCOutput();
        }, cancellationToken);
    }
}

using CartModule.Contracts;
using MediatR;

namespace CartModule.Application.UseCases.RemovePurchasedItems;

internal sealed record RemovePurchasedItems_UCInput(Guid CustomerId, List<PurchasedCartItem> Items) : IRequest<RemovePurchasedItems_UCOutput>;

namespace OrderingModule.Domain.ValueObjects;

internal sealed record CheckoutRequestedItem(Guid ProductId, int Quantity);

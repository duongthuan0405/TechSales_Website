namespace OrderingModule.Domain.ValueObjects;

internal sealed record CheckoutLine(Guid ProductId, long Price, int Quantity);

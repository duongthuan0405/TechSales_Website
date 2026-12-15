namespace OrderingModule.Presentation.DTOs;

public sealed record CheckoutRequest(List<CheckoutItemRequest?>? Items, Guid AddressId, string? VoucherCode,
    Guid TransactionMethodId = default);

public sealed record CheckoutItemRequest(Guid ProductId, int Quantity);

namespace OrderingModule.Presentation.DTOs;

public sealed record CheckoutRequest(List<CheckoutItemRequest?>? Items, Guid AddressId, string? VoucherCode);

public sealed record CheckoutItemRequest(Guid ProductId, int Quantity);

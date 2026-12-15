namespace OrderingModule.Domain.ValueObjects;

internal sealed record CheckoutVoucher(Guid Id, bool IsActive, DateTimeOffset StartsAt, DateTimeOffset EndsAt,
    int RemainingUses, long MinimumProductAmount, string DiscountKind, long DiscountValue,
    long? MaximumDiscountAmount, string Scope);

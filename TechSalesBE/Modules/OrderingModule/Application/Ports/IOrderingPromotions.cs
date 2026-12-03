namespace OrderingModule.Application.Ports;

public interface IOrderingPromotions
{
    Task<OrderingVoucher?> GetVoucherAsync(string code, CancellationToken cancellationToken);

}

public sealed record OrderingVoucher(Guid Id, string Code, bool IsActive, DateTimeOffset StartsAt,
    DateTimeOffset EndsAt, int RemainingUses, long MinimumProductAmount, string DiscountKind,
    long DiscountValue, long? MaximumDiscountAmount, string Scope);

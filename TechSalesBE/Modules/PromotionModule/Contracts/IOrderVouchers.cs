namespace PromotionModule.Contracts;

public interface IOrderVouchers
{
    Task<OrderVoucherSnapshot?> GetAsync(string code, CancellationToken cancellationToken = default);
    Task UseAsync(Guid voucherId, Guid orderId, Guid customerId, long productAmount, long discountAmount, CancellationToken cancellationToken = default);
    Task RestoreAsync(Guid orderId, CancellationToken cancellationToken = default);
}

public sealed record OrderVoucherSnapshot(Guid Id, string Code, bool IsActive, DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt, int? MaxUsage, int UsedCount, long MinimumAmount, string Kind, long Value, long? MaximumDiscountAmount = null);

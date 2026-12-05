namespace OrderingModule.Application.Ports;

public interface IOrderingPromotions
{
    Task<OrderingVoucher?> GetVoucherAsync(string code, CancellationToken cancellationToken);

    Task UseAsync(Guid voucherId, Guid orderId, Guid customerId, long productAmount, long discountAmount,
        CancellationToken cancellationToken);

    // Hoàn theo OrderId để luồng hủy dùng cùng một port, không cần lưu VoucherId ở Order.
    Task RestoreUsageAsync(Guid orderId, CancellationToken cancellationToken);
}

public sealed record OrderingVoucher(Guid Id, string Code, bool IsActive, DateTimeOffset StartsAt,
    DateTimeOffset EndsAt, int RemainingUses, long MinimumProductAmount, string DiscountKind,
    long DiscountValue, long? MaximumDiscountAmount, string Scope);

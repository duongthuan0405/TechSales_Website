using OrderingModule.Application.Ports;
using PromotionModule.Contracts;
namespace TechSalesBE.WebAPI.Integration;
internal sealed class OrderingPromotionsAdapter : IOrderingPromotions
{
    private readonly IOrderVouchers _vouchers;
    public OrderingPromotionsAdapter(IOrderVouchers vouchers)
    {
        _vouchers = vouchers;
    }
    public async Task<OrderingVoucher?> GetVoucherAsync(string code, CancellationToken cancellationToken)
    {
        var row = await _vouchers.GetAsync(code, cancellationToken);
        if (row == null)
        {
            return null;
        }
        int remaining = row.MaxUsage.HasValue ? Math.Max(0, row.MaxUsage.Value - row.UsedCount) : int.MaxValue - row.UsedCount;
        string kind = row.Kind == "PERCENT" ? "PERCENTAGE" : row.Kind;
        return new OrderingVoucher(row.Id, row.Code, row.IsActive, row.StartsAt ?? DateTimeOffset.MinValue,
            row.EndsAt ?? DateTimeOffset.MaxValue, remaining, row.MinimumAmount, kind, row.Value, row.MaximumDiscountAmount, "PRODUCT");
    }
    public Task UseAsync(Guid voucherId, Guid orderId, Guid customerId, long productAmount, long discountAmount, CancellationToken cancellationToken)
    {
        return _vouchers.UseAsync(voucherId, orderId, customerId, productAmount, discountAmount, cancellationToken);
    }
    public Task RestoreUsageAsync(Guid orderId, CancellationToken cancellationToken)
    {
        return _vouchers.RestoreAsync(orderId, cancellationToken);
    }
}

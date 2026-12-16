namespace PromotionModule.Contracts;

public interface IOrderVoucherReportingQuery
{
    // Đọc số tiền giảm cho hàng đã ghi khi dùng voucher, theo lô ID đơn.
    Task<List<OrderGoodsDiscount>> GetAppliedGoodsDiscountsAsync(List<Guid> orderIds,
        CancellationToken cancellationToken);
}

public sealed record OrderGoodsDiscount(Guid OrderId, long Amount);

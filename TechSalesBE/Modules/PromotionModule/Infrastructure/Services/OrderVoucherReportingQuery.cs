using Microsoft.EntityFrameworkCore;
using PromotionModule.Contracts;
using PromotionModule.Infrastructure.Persistence;

namespace PromotionModule.Infrastructure.Services;

internal sealed class OrderVoucherReportingQuery : IOrderVoucherReportingQuery
{
    private readonly PromotionDbContext _db;

    public OrderVoucherReportingQuery(PromotionDbContext db)
    {
        _db = db;
    }

    public Task<List<OrderGoodsDiscount>> GetAppliedGoodsDiscountsAsync(List<Guid> orderIds,
        CancellationToken cancellationToken)
    {
        // Luồng áp dụng voucher hiện tại xác thực DiscountAmount trên ProductAmount trước khi lưu.
        return _db.OrderVouchers.AsNoTracking()
            .Where(voucher => orderIds.Contains(voucher.OrderId) && !voucher.Restored)
            .Select(voucher => new OrderGoodsDiscount(voucher.OrderId, voucher.DiscountAmount))
            .ToListAsync(cancellationToken);
    }
}

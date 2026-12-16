using Microsoft.EntityFrameworkCore;
using OrderingModule.Contracts;
using OrderingModule.Domain.Enums;
using OrderingModule.Infrastructure.Persistence;
using OrderingModule.Infrastructure.Persistence.Models;

namespace OrderingModule.Infrastructure.Services;

internal sealed class OrderReportingQuery : IOrderReportingQuery
{
    private readonly OrderingDbContext _db;

    public OrderReportingQuery(OrderingDbContext db)
    {
        _db = db;
    }

    public Task<List<OrderReportingRow>> GetCreatedInPeriodAsync(DateTimeOffset fromInclusive,
        DateTimeOffset toExclusive, CancellationToken cancellationToken)
    {
        return ReadAsync(_db.Orders.Where(order => order.CreatedAt >= fromInclusive && order.CreatedAt < toExclusive),
            cancellationToken);
    }

    public Task<List<OrderReportingRow>> GetByIdsAsync(List<Guid> orderIds, CancellationToken cancellationToken)
    {
        return ReadAsync(_db.Orders.Where(order => orderIds.Contains(order.Id)), cancellationToken);
    }

    public Task<List<OrderReportingRow>> GetDeliveredCreatedBeforeAsync(DateTimeOffset toExclusive,
        CancellationToken cancellationToken)
    {
        // CreatedAt chỉ loại đơn chưa tồn tại trước cuối kỳ. Nó không phải ngày giao hàng.
        return ReadAsync(_db.Orders.Where(order => order.Status == OrderStatus.DELIVERED && order.CreatedAt < toExclusive),
            cancellationToken);
    }

    public Task<List<OrderReportingGoods>> GetGoodsByOrderIdsAsync(List<Guid> orderIds,
        CancellationToken cancellationToken)
    {
        // Đây là tổng giảm của đơn. Adapter báo cáo đối chiếu với bản ghi giảm giá hàng từ Promotion.
        return _db.Orders.AsNoTracking().Where(order => orderIds.Contains(order.Id))
            .Select(order => new OrderReportingGoods(order.Id, order.DiscountAmount,
                order.Items.OrderBy(item => item.ProductId)
                    .Select(item => new OrderReportingLine(item.ProductId, item.Price, item.Quantity)).ToList()))
            .ToListAsync(cancellationToken);
    }

    private static async Task<List<OrderReportingRow>> ReadAsync(IQueryable<OrderDbModel> query,
        CancellationToken cancellationToken)
    {
        var rows = await query.AsNoTracking()
            .Select(order => new { order.Id, order.Status, order.TotalAmount, order.CreatedAt })
            .ToListAsync(cancellationToken);

        // TODO: Map DeliveredAt từ mốc giao hàng thực tế do Ordering lưu hoặc xác nhận.
        // Giữ null khi chưa có nguồn đáng tin cậy. CreatedAt và UpdatedAt có ý nghĩa khác.
        return rows.Select(row => new OrderReportingRow(row.Id, row.Status.ToString(), row.TotalAmount, row.CreatedAt))
            .ToList();
    }
}

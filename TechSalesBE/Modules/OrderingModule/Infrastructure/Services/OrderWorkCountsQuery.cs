using Microsoft.EntityFrameworkCore;
using OrderingModule.Contracts;
using OrderingModule.Domain.Enums;
using OrderingModule.Infrastructure.Persistence;

namespace OrderingModule.Infrastructure.Services;

internal sealed class OrderWorkCountsQuery : IOrderWorkCounts
{
    private readonly OrderingDbContext _db;

    public OrderWorkCountsQuery(OrderingDbContext db)
    {
        _db = db;
    }

    public async Task<OrderWorkCounts> GetAsync(CancellationToken cancellationToken = default)
    {
        OrderWorkCounts? counts = await _db.Orders.AsNoTracking()
            .Where(order => order.Status == OrderStatus.PENDING || order.Status == OrderStatus.APPROVED
                || order.Status == OrderStatus.SHIPPING)
            .GroupBy(order => 1)
            .Select(group => new OrderWorkCounts(
                group.Count(order => order.Status == OrderStatus.PENDING),
                group.Count(order => order.Status == OrderStatus.APPROVED),
                group.Count(order => order.Status == OrderStatus.SHIPPING)))
            .SingleOrDefaultAsync(cancellationToken);
        return counts ?? new OrderWorkCounts(0, 0, 0);
    }
}

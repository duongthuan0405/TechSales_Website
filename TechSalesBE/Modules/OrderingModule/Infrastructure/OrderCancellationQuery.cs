using Microsoft.EntityFrameworkCore;
using OrderingModule.Contracts;
using OrderingModule.Domain.Enums;
using OrderingModule.Infrastructure.Persistence;

namespace OrderingModule.Infrastructure;

internal sealed class OrderCancellationQuery : IOrderCancellationQuery
{
    private readonly OrderingDbContext _db;
    public OrderCancellationQuery(OrderingDbContext db)
    {
        _db = db;
    }

    public Task<bool> IsCancelledAsync(Guid orderId, CancellationToken cancellationToken = default)
    {
        return _db.Orders.AsNoTracking().AnyAsync(row => row.Id == orderId
            && row.Status == OrderStatus.CANCELLED, cancellationToken);
    }
}

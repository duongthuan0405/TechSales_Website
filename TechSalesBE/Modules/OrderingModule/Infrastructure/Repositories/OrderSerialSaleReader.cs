using Microsoft.EntityFrameworkCore;
using OrderingModule.Application.Repositories;
using OrderingModule.Domain.ValueObjects;
using OrderingModule.Infrastructure.Persistence;
using OrderingModule.Infrastructure.Persistence.Models;

namespace OrderingModule.Infrastructure.Repositories;

internal sealed class OrderSerialSaleReader : IOrderSerialSaleReader
{
    private readonly OrderingDbContext _db;

    public OrderSerialSaleReader(OrderingDbContext db)
    {
        _db = db;
    }

    public async Task<List<OrderSerialSale>> GetAsync(string serialNumber, Guid? productId, CancellationToken cancellationToken)
    {
        IQueryable<OrderItemUnitDbModel> query = _db.OrderItemUnits.AsNoTracking()
            .Where(unit => unit.SerialNumber == serialNumber);
        if (productId.HasValue)
        {
            query = query.Where(unit => unit.ProductId == productId.Value);
        }
        return await query.Select(unit => new OrderSerialSale(unit.OrderId, unit.OrderItem.Order.UserId,
            unit.ProductId, unit.SerialNumber, unit.OrderItem.Order.Status, unit.OrderItem.Order.CreatedAt))
            .ToListAsync(cancellationToken);
    }
}

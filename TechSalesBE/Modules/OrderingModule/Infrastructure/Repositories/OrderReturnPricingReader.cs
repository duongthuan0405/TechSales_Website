using Microsoft.EntityFrameworkCore;
using OrderingModule.Application.Repositories;
using OrderingModule.Domain.ValueObjects;
using OrderingModule.Infrastructure.Persistence;
using OrderingModule.Infrastructure.Persistence.Models;

namespace OrderingModule.Infrastructure.Repositories;

internal sealed class OrderReturnPricingReader : IOrderReturnPricingReader
{
    private readonly OrderingDbContext _db;

    public OrderReturnPricingReader(OrderingDbContext db)
    {
        _db = db;
    }

    public async Task<OrderReturnPricing?> GetAsync(Guid orderId, CancellationToken cancellationToken)
    {
        OrderDbModel? order = await _db.Orders.AsNoTracking().Include(row => row.Items)
            .ThenInclude(item => item.Units).SingleOrDefaultAsync(row => row.Id == orderId, cancellationToken);
        if (order == null)
        {
            return null;
        }
        List<OrderReturnLinePricing> lines = order.Items.Select(item => new OrderReturnLinePricing(
            item.ProductId, item.Price, item.Quantity, item.Units.Select(unit => unit.SerialNumber).ToList())).ToList();
        return new OrderReturnPricing(order.Id, order.UserId, order.Status.ToString(), order.TotalProductAmount,
            order.ShippingFee, order.DiscountAmount, order.TotalAmount, order.ProductDiscountAmount, lines);
    }
}

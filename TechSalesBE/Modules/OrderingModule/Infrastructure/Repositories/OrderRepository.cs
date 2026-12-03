using Microsoft.EntityFrameworkCore;
using OrderingModule.Application.Repositories;
using OrderingModule.Domain.Entities;
using OrderingModule.Infrastructure.Persistence;
using OrderingModule.Infrastructure.Persistence.Models;

namespace OrderingModule.Infrastructure.Repositories;

internal sealed class OrderRepository : IOrderRepository
{
    private readonly OrderingDbContext _dbContext;

    public OrderRepository(OrderingDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task AddAsync(Order order, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        OrderDbModel model = new OrderDbModel
        {
            Id = order.Id,
            UserId = order.UserId,
            Status = order.Status,
            TotalProductAmount = order.TotalProductAmount,
            ShippingFee = order.ShippingFee,
            DiscountAmount = order.DiscountAmount,
            TotalAmount = order.TotalAmount,
            ShippingAddressSnapshot = order.ShippingAddressSnapshot,
            CreatedAt = order.CreatedAt,
            UpdatedAt = order.UpdatedAt
        };

        foreach (OrderItem item in order.Items)
        {
            model.Items.Add(new OrderItemDbModel
            {
                OrderId = order.Id,
                ProductId = item.ProductId,
                Price = item.Price,
                Quantity = item.Quantity
            });
        }

        await _dbContext.Orders.AddAsync(model, cancellationToken);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

}

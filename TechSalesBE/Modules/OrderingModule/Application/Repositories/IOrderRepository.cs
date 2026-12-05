using OrderingModule.Domain.Entities;
using OrderingModule.Domain.Enums;

namespace OrderingModule.Application.Repositories;

internal interface IOrderRepository
{
    Task<Order?> GetByIdAsync(Guid orderId, CancellationToken cancellationToken);
    Task<Order?> GetByIdForUpdateAsync(Guid orderId, CancellationToken cancellationToken);
    Task<List<OrderItem>> GetItemsByOrderIdAsync(Guid orderId, CancellationToken cancellationToken);
    Task<OrderPage> GetPageAsync(OrderQueryFilter filter, CancellationToken cancellationToken);
    Task AddAsync(Order order, CancellationToken cancellationToken);
    Task AddOrderItemUnitsAsync(List<OrderItemUnit> units, CancellationToken cancellationToken);
    Task UpdateAsync(Order order, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

internal sealed record OrderQueryFilter(Guid? OrderId, Guid? CustomerId, OrderStatus? Status,
    DateTimeOffset? From, DateTimeOffset? To, int PageNumber, int PageSize);

internal sealed record OrderPage(List<Order> Items, int TotalCount);

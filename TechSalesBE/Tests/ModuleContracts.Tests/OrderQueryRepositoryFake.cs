using OrderingModule.Application.Repositories;
using OrderingModule.Domain.Entities;
using OrderingModule.Domain.Enums;

namespace ModuleContracts.Tests;

internal sealed class OrderQueryRepositoryFake : IOrderRepository
{
    public Order? StoredOrder { get; set; }
    public int Reads { get; private set; }
    public Exception? ReadFailure { get; set; }

    public Task<Order?> GetByIdAsync(Guid orderId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Reads++;
        if (ReadFailure != null)
        {
            throw ReadFailure;
        }

        if (StoredOrder != null && StoredOrder.Id == orderId)
        {
            return Task.FromResult<Order?>(StoredOrder);
        }

        return Task.FromResult<Order?>(null);
    }

    public Task<Order?> GetByIdForUpdateAsync(Guid orderId, CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }

    public Task<List<OrderItem>> GetItemsByOrderIdAsync(Guid orderId, CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }

    public Task<OrderPage> GetPageAsync(OrderQueryFilter filter, CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }

    public Task AddAsync(Order order, CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }

    public Task AddOrderItemUnitsAsync(List<OrderItemUnit> units, CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }

    public Task UpdateAsync(Order order, CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }

    public static Order Purchase(string status, List<string>? serials = null)
    {
        Guid orderId = Guid.NewGuid();
        OrderItem item = new OrderItem(orderId, Guid.NewGuid(), 200_000, 2, serials);
        return new Order(orderId, Guid.NewGuid(), Enum.Parse<OrderStatus>(status),
            400_000, 30_000, 10_000, 420_000, "Địa chỉ tại thời điểm mua hàng",
            new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero), null, new List<OrderItem> { item });
    }
}

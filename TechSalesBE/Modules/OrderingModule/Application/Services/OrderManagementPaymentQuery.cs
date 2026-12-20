using OrderingModule.Application.Repositories;
using OrderingModule.Contracts;
using OrderingModule.Domain.Entities;
using OrderingModule.Domain.Enums;

namespace OrderingModule.Application.Services;

internal sealed class OrderManagementPaymentQuery : IOrderManagementPaymentQuery
{
    private readonly IOrderRepository _orders;
    public OrderManagementPaymentQuery(IOrderRepository orders)
    {
        _orders = orders;
    }
    public async Task<ManagedOrderPaymentSnapshot?> GetAsync(Guid orderId, CancellationToken cancellationToken = default)
    {
        Order? order = await _orders.GetByIdAsync(orderId, cancellationToken);
        if (order == null)
        {
            return null;
        }
        return new ManagedOrderPaymentSnapshot(order.Id, order.UserId, order.TotalAmount, order.Status == OrderStatus.CANCELLED);
    }
}

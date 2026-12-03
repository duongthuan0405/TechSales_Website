using CommonModule.BusinessExceptions;
using OrderingModule.Application.Ports;

namespace TechSalesBE.WebAPI.Integration;

// Adapter tạm cho chữ ký giữ số lượng; người 3 sở hữu/mở rộng cùng bộ Inventory khi ghép vòng đời.
internal sealed class OrderingInventoryAdapter : IOrderingInventory
{
    private readonly OrderingCheckoutMockData _data;

    public OrderingInventoryAdapter(OrderingCheckoutMockData data)
    {
        _data = data;
    }

    public Task ReserveAsync(Guid orderId, List<OrderingInventoryItem> items, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // TODO: Gọi contract Inventory thật; lúc tạo đơn chỉ giữ số lượng, không gán serial.
        lock (_data.SyncRoot)
        {
            _data.ReserveCalls++;
            if (_data.FailInventoryReserve)
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, OrderingMockMessage.InventoryFailed);
            }

            if (_data.Reservations.ContainsKey(orderId))
            {
                return Task.CompletedTask;
            }

            foreach (OrderingInventoryItem item in items)
            {
                _data.AvailableStock.TryGetValue(item.ProductId, out int available);
                if (item.Quantity > available)
                {
                    throw new BusinessException(BusinessExceptionCode.CONFLICT, OrderingMockMessage.InventoryInsufficient);
                }
            }

            foreach (OrderingInventoryItem item in items)
            {
                _data.AvailableStock[item.ProductId] -= item.Quantity;
            }

            _data.Reservations.Add(orderId, new List<OrderingInventoryItem>(items));
            return Task.CompletedTask;
        }
    }

    public Task ReleaseAsync(Guid orderId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_data.SyncRoot)
        {
            _data.ReleaseCalls++;
            if (_data.FailInventoryRelease)
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, OrderingMockMessage.InventoryReleaseFailed);
            }

            if (_data.Reservations.TryGetValue(orderId, out List<OrderingInventoryItem>? items))
            {
                foreach (OrderingInventoryItem item in items)
                {
                    _data.AvailableStock[item.ProductId] += item.Quantity;
                }

                _data.Reservations.Remove(orderId);
            }

            return Task.CompletedTask;
        }
    }
}

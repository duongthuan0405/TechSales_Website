using CommonModule.BusinessExceptions;
using Microsoft.Extensions.Logging;
using OrderingModule.Application.Ports;

namespace TechSalesBE.WebAPI.Integration;

internal sealed class OrderingInventoryAdapter : IOrderingInventory
{
    private readonly OrderingCheckoutMockData _data;
    private readonly ILogger<OrderingInventoryAdapter>? _logger;

    public OrderingInventoryAdapter(
        OrderingCheckoutMockData data,
        ILogger<OrderingInventoryAdapter>? logger = null)
    {
        _data = data;
        _logger = logger;
    }

    public OrderingInventoryAdapter(ILogger<OrderingInventoryAdapter> logger)
        : this(new OrderingCheckoutMockData(), logger)
    {
    }

    public Task ReserveAsync(
        Guid orderId,
        List<OrderingInventoryItem> items,
        CancellationToken cancellationToken)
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

    public Task MarkUnitsSoldAsync(
        List<OrderingProductSerial> units,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (units.Count == 0)
        {
            return Task.CompletedTask;
        }

        _logger?.LogWarning(
            "Mock Ordering Inventory adapter received {UnitCount} units. No Inventory data was updated.",
            units.Count);

        return Task.CompletedTask;
    }
}

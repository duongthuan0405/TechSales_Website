namespace OrderingModule.Application.Ports;

// Chữ ký giữ số lượng phục vụ CreateOrder; người 3 mở rộng cùng bộ port khi ghép vòng đời/serial.
public interface IOrderingInventory
{
    Task ReserveAsync(Guid orderId, List<OrderingInventoryItem> items, CancellationToken cancellationToken);
    Task ReleaseAsync(Guid orderId, CancellationToken cancellationToken);
}

public sealed record OrderingInventoryItem(Guid ProductId, int Quantity);

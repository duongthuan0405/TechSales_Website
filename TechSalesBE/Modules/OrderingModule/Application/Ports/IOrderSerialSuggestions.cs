namespace OrderingModule.Application.Ports;

public interface IOrderSerialSuggestions
{
    Task<List<OrderingProductSerial>> SuggestAsync(List<OrderingInventoryItem> items, CancellationToken cancellationToken);
}

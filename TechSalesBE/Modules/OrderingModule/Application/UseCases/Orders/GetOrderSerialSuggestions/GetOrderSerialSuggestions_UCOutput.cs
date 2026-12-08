using OrderingModule.Application.Ports;

namespace OrderingModule.Application.UseCases.Orders.GetOrderSerialSuggestions;

internal sealed record GetOrderSerialSuggestions_UCOutput(Guid OrderId, List<OrderingProductSerial> Units);

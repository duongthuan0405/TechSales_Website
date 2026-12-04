namespace OrderingModule.Application.UseCases.ShipOrder;

internal sealed record ShipOrder_UCOutput(Guid OrderId, string Status);

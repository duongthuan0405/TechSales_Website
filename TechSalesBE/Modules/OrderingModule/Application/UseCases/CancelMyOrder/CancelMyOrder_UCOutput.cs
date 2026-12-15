namespace OrderingModule.Application.UseCases.CancelMyOrder;

internal sealed record CancelMyOrder_UCOutput(Guid OrderId, string Status);

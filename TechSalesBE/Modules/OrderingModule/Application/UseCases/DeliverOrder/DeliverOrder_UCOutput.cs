namespace OrderingModule.Application.UseCases.DeliverOrder;

internal sealed record DeliverOrder_UCOutput(Guid OrderId, string Status);

namespace OrderingModule.Application.UseCases.CancelOrderForManagement;

internal sealed record CancelOrderForManagement_UCOutput(Guid OrderId, string Status);

using MediatR;

namespace OrderingModule.Application.UseCases.CancelOrderForManagement;

internal sealed record CancelOrderForManagement_UCInput(Guid OrderId) : IRequest<CancelOrderForManagement_UCOutput>;

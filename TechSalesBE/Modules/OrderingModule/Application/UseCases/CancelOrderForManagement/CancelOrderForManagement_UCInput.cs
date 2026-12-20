using MediatR;

namespace OrderingModule.Application.UseCases.CancelOrderForManagement;

internal sealed record CancelOrderForManagement_UCInput(Guid OrderId, Guid? ActorId = null) : IRequest<CancelOrderForManagement_UCOutput>;

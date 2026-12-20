using MediatR;

namespace OrderingModule.Application.UseCases.DeliverOrder;

internal sealed record DeliverOrder_UCInput(Guid OrderId, Guid? ActorId = null) : IRequest<DeliverOrder_UCOutput>;

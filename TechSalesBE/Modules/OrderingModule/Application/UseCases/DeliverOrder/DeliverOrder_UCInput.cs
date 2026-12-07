using MediatR;

namespace OrderingModule.Application.UseCases.DeliverOrder;

internal sealed record DeliverOrder_UCInput(Guid OrderId) : IRequest<DeliverOrder_UCOutput>;

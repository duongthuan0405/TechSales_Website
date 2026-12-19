using MediatR;

namespace OrderingModule.Application.UseCases.CancelMyOrder;

internal sealed record CancelMyOrder_UCInput(Guid CustomerId, Guid OrderId) : IRequest<CancelMyOrder_UCOutput>;

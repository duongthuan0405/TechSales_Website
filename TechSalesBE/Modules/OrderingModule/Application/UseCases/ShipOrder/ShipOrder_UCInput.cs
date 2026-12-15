using MediatR;

namespace OrderingModule.Application.UseCases.ShipOrder;

internal sealed record ShipOrder_UCInput(Guid OrderId) : IRequest<ShipOrder_UCOutput>;

using MediatR;

namespace OrderingModule.Application.UseCases.ShipOrder;

internal sealed record ShipOrder_UCInput(Guid OrderId, Guid? ActorId = null,
    string? ShippingNote = null) : IRequest<ShipOrder_UCOutput>;

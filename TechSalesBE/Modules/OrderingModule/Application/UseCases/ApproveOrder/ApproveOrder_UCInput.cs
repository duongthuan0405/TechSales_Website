using OrderingModule.Application.Ports;
using MediatR;

namespace OrderingModule.Application.UseCases.ApproveOrder;

internal sealed record ApproveOrder_UCInput(Guid OrderId, List<OrderingProductSerial> Units, Guid? ActorId = null) : IRequest<ApproveOrder_UCOutput>;

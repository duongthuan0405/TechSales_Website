using OrderingModule.Application.Ports;
using MediatR;

namespace OrderingModule.Application.UseCases.ApproveOrder;

internal sealed record ApproveOrder_UCInput(Guid OrderId, List<OrderingProductSerial> Units) : IRequest<ApproveOrder_UCOutput>;

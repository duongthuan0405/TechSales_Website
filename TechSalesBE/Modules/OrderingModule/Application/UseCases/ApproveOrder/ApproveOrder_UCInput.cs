using MediatR;

namespace OrderingModule.Application.UseCases.ApproveOrder;

internal sealed record ApproveOrder_UCInput(Guid OrderId) : IRequest<ApproveOrder_UCOutput>;

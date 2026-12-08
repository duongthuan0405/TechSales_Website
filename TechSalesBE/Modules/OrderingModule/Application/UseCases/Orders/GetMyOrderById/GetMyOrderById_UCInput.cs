using MediatR;

namespace OrderingModule.Application.UseCases.Orders.GetMyOrderById;

internal sealed record GetMyOrderById_UCInput(Guid CustomerId, Guid OrderId) : IRequest<GetMyOrderById_UCOutput>;

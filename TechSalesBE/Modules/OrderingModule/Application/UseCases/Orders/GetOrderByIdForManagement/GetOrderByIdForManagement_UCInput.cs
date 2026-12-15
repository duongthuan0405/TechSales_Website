using MediatR;

namespace OrderingModule.Application.UseCases.Orders.GetOrderByIdForManagement;

internal sealed record GetOrderByIdForManagement_UCInput(Guid OrderId) : IRequest<GetOrderByIdForManagement_UCOutput>;

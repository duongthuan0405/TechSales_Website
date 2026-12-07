using MediatR;
using OrderingModule.Domain.Constants;

namespace OrderingModule.Application.UseCases.Orders.GetMyOrders;

internal sealed record GetMyOrders_UCInput(
    Guid CustomerId, string? Status = null, int PageNumber = 1, int PageSize = OrderQueryLimits.DefaultPageSize)
    : IRequest<GetMyOrders_UCOutput>;

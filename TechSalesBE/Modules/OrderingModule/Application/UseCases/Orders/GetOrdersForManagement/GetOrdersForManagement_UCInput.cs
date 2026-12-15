using MediatR;
using OrderingModule.Domain.Constants;

namespace OrderingModule.Application.UseCases.Orders.GetOrdersForManagement;

internal sealed record GetOrdersForManagement_UCInput(
    Guid? OrderId = null, Guid? CustomerId = null, string? Status = null,
    DateTimeOffset? From = null, DateTimeOffset? To = null,
    int PageNumber = 1, int PageSize = OrderQueryLimits.DefaultPageSize) : IRequest<GetOrdersForManagement_UCOutput>;

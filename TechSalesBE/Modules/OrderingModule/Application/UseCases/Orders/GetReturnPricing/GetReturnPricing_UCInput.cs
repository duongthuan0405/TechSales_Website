using MediatR;

namespace OrderingModule.Application.UseCases.Orders.GetReturnPricing;

internal sealed record GetReturnPricing_UCInput(Guid OrderId) : IRequest<GetReturnPricing_UCOutput>;

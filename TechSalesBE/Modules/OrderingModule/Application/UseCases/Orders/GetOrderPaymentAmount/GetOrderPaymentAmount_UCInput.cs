using MediatR;

namespace OrderingModule.Application.UseCases.Orders.GetOrderPaymentAmount;

internal sealed record GetOrderPaymentAmount_UCInput(Guid OrderId) : IRequest<GetOrderPaymentAmount_UCOutput>;

using MediatR;

namespace OrderingModule.Application.UseCases.Orders.CheckOrderPayment;

internal sealed record CheckOrderPayment_UCInput(Guid OrderId, Guid CustomerId) : IRequest<CheckOrderPayment_UCOutput>;

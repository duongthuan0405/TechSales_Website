using MediatR;

namespace OrderingModule.Application.UseCases.Orders.CheckOrderReviewEligibility;

internal sealed record CheckOrderReviewEligibility_UCInput(Guid CustomerId, Guid ProductId)
    : IRequest<CheckOrderReviewEligibility_UCOutput>;

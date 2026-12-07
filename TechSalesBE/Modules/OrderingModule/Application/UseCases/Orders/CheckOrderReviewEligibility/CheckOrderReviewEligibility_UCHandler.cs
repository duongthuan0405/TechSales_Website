using MediatR;
using OrderingModule.Application.Repositories;
using OrderingModule.Domain.Enums;
using OrderingModule.Domain.Rules;

namespace OrderingModule.Application.UseCases.Orders.CheckOrderReviewEligibility;

internal sealed class CheckOrderReviewEligibility_UCHandler
    : IRequestHandler<CheckOrderReviewEligibility_UCInput, CheckOrderReviewEligibility_UCOutput>
{
    private readonly IOrderReviewEligibilityRepository _repository;

    public CheckOrderReviewEligibility_UCHandler(IOrderReviewEligibilityRepository repository)
    {
        _repository = repository;
    }

    public async Task<CheckOrderReviewEligibility_UCOutput> Handle(
        CheckOrderReviewEligibility_UCInput input, CancellationToken cancellationToken)
    {
        List<OrderStatus> statuses = await _repository.GetPurchaseStatusesAsync(
            input.CustomerId, input.ProductId, cancellationToken);

        ReviewEligibility eligibility = OrderReviewRules.GetEligibility(statuses);
        return new CheckOrderReviewEligibility_UCOutput(eligibility);
    }
}

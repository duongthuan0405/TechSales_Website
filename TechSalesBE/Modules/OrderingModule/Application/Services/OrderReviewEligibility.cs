using MediatR;
using OrderingModule.Application.UseCases.Orders.CheckOrderReviewEligibility;
using OrderingModule.Contracts;
using OrderingModule.Domain.Enums;

namespace OrderingModule.Application.Services;

internal sealed class OrderReviewEligibility : IOrderReviewEligibility
{
    private readonly ISender _sender;

    public OrderReviewEligibility(ISender sender)
    {
        _sender = sender;
    }

    public async Task<OrderReviewEligibilityResult> CheckAsync(
        Guid customerId, Guid productId, CancellationToken cancellationToken = default)
    {
        CheckOrderReviewEligibility_UCInput input = new CheckOrderReviewEligibility_UCInput(customerId, productId);
        CheckOrderReviewEligibility_UCOutput output = await _sender.Send(input, cancellationToken);

        OrderReviewEligibilityStatus status = output.Eligibility switch
        {
            ReviewEligibility.NoMatchingOrder => OrderReviewEligibilityStatus.NoMatchingOrder,
            ReviewEligibility.NotDelivered => OrderReviewEligibilityStatus.NotDelivered,
            ReviewEligibility.Eligible => OrderReviewEligibilityStatus.Eligible,
            _ => throw new ArgumentOutOfRangeException(nameof(output.Eligibility))
        };

        return new OrderReviewEligibilityResult(status);
    }
}

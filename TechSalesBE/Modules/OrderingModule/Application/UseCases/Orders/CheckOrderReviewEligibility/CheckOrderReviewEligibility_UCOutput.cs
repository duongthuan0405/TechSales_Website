using OrderingModule.Domain.Enums;

namespace OrderingModule.Application.UseCases.Orders.CheckOrderReviewEligibility;

internal sealed record CheckOrderReviewEligibility_UCOutput(ReviewEligibility Eligibility);

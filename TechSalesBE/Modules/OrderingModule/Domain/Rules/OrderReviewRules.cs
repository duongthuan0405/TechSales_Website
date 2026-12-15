using OrderingModule.Domain.Enums;

namespace OrderingModule.Domain.Rules;

internal static class OrderReviewRules
{
    public static bool IsValidId(Guid id)
    {
        return id != Guid.Empty;
    }

    public static ReviewEligibility GetEligibility(List<OrderStatus> purchaseStatuses)
    {
        if (purchaseStatuses.Count == 0)
        {
            return ReviewEligibility.NoMatchingOrder;
        }

        foreach (OrderStatus status in purchaseStatuses)
        {
            if (status == OrderStatus.DELIVERED)
            {
                return ReviewEligibility.Eligible;
            }
        }

        return ReviewEligibility.NotDelivered;
    }
}

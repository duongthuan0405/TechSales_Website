using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Domain.ValueObjects;

namespace AfterSaleModule.Domain.Rules;

internal static class RepairTicketBillingRules
{
    public static long? GetTotalAmount(List<RepairBillingItem>? items)
    {
        if (items == null || items.Count == 0)
        {
            return null;
        }

        long total = 0;
        foreach (RepairBillingItem item in items)
        {
            if (!Enum.IsDefined(item.Status))
            {
                return null;
            }

            if (!item.TotalAmount.HasValue || item.TotalAmount.Value < 0)
            {
                return null;
            }

            if (item.Status == RepairTicketItemStatus.CANCELLED)
            {
                if (item.TotalAmount.Value != 0
                    || item.CustomerApprovedAt.HasValue
                    || item.CustomerApprovalRecordedBy.HasValue
                    || item.RepairFinishedAt.HasValue)
                {
                    return null;
                }
            }
            else if (!IsApprovedQuote(item))
            {
                return null;
            }

            total = checked(total + item.TotalAmount.Value);
        }

        return total;
    }

    private static bool IsApprovedQuote(RepairBillingItem item)
    {
        if (!item.RepairType.HasValue || !Enum.IsDefined(item.RepairType.Value))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(item.CheckingResult)
            || string.IsNullOrWhiteSpace(item.SolutionDescription))
        {
            return false;
        }

        if (!item.CustomerApprovedAt.HasValue
            || !item.CustomerApprovalRecordedBy.HasValue
            || item.CustomerApprovalRecordedBy.Value == Guid.Empty)
        {
            return false;
        }

        return true;
    }
}

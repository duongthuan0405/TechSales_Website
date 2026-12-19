using AfterSaleModule.Domain.Constants;
using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Domain.Exceptions;
using CommonModule.Domain.Exceptions;

namespace AfterSaleModule.Domain.Rules;

internal static class ReturnTicketBillingRules
{
    public static long? GetApprovedRefundAmount(List<ReturnTicketItem> items)
    {
        if (items.Count < ReturnTicketLimits.MinimumItemCount)
        {
            return null;
        }

        try
        {
            long total = 0;
            foreach (ReturnTicketItem item in items)
            {
                if (item.Decision == ReturnItemDecision.PENDING || !item.RefundAmount.HasValue
                    || item.RefundAmount.Value < ReturnTicketLimits.MinimumRefundAmount)
                {
                    return null;
                }

                total = checked(total + item.RefundAmount.Value);
            }

            return total;
        }
        catch (OverflowException error)
        {
            throw new DomainException(DomainExceptionCode.ReturnAmountOverflow, DomainExceptionMessage.ReturnAmountOverflow, error);
        }
    }

    public static bool ReadyForRefund(ReturnTicketStatus status, List<ReturnTicketItem> items)
    {
        bool reviewed = status == ReturnTicketStatus.PROCESSING || status == ReturnTicketStatus.COMPLETED;
        return reviewed && GetApprovedRefundAmount(items).HasValue
            && items.All(item => item.Decision != ReturnItemDecision.ACCEPTED || item.InventoryProcessedAt.HasValue);
    }

    public static bool CanCompleteWithoutRefund(List<ReturnTicketItem> items)
    {
        long? amount = GetApprovedRefundAmount(items);
        return amount.HasValue && amount.Value == ReturnTicketLimits.MinimumRefundAmount
            && items.All(item => !ReturnTicketRules.IsHeldByStore(item));
    }

    public static bool CanComplete(List<ReturnTicketItem> items, long successfulRefundAmount)
    {
        long? amount = GetApprovedRefundAmount(items);
        return amount.HasValue && successfulRefundAmount >= amount.Value
            && items.All(item => !ReturnTicketRules.IsHeldByStore(item));
    }
}

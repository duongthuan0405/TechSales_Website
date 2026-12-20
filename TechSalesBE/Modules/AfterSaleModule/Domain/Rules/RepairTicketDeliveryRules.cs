using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Domain.Exceptions;
using AfterSaleModule.Domain.ValueObjects;
using CommonModule.Domain.Exceptions;

namespace AfterSaleModule.Domain.Rules;

internal static class RepairTicketDeliveryRules
{
    public static void EnsureValidSelection(List<Guid>? itemIds, List<RepairTicketItem> ticketItems)
    {
        if (itemIds == null || itemIds.Count == 0 || itemIds.Any(itemId => itemId == Guid.Empty)
            || itemIds.Distinct().Count() != itemIds.Count)
        {
            throw new DomainException(DomainExceptionCode.InvalidRepairDelivery,
                DomainExceptionMessage.InvalidRepairDelivery);
        }

        HashSet<Guid> ticketItemIds = ticketItems.Select(item => item.Id).ToHashSet();
        if (itemIds.Any(itemId => !ticketItemIds.Contains(itemId)))
        {
            throw new DomainException(DomainExceptionCode.InvalidRepairDelivery,
                DomainExceptionMessage.InvalidRepairDelivery);
        }
    }

    public static bool ValidItemIds(List<Guid>? itemIds)
    {
        if (itemIds == null || itemIds.Count == 0)
        {
            return false;
        }

        if (itemIds.Any(itemId => itemId == Guid.Empty))
        {
            return false;
        }

        return itemIds.Distinct().Count() == itemIds.Count;
    }

    public static void EnsureFreeBilling(RepairBillingAssessment? assessment)
    {
        if (assessment == null || !assessment.AmountPayable.HasValue
            || assessment.AmountPayable.Value != 0)
        {
            throw new DomainException(DomainExceptionCode.RepairDeliveryBillingConflict,
                DomainExceptionMessage.RepairDeliveryBillingConflict);
        }
    }

    public static void EnsurePaidOrFreeBilling(RepairBillingAssessment? assessment, bool paid)
    {
        if (assessment == null || !assessment.AmountPayable.HasValue || assessment.AmountPayable.Value < 0
            || (assessment.AmountPayable.Value > 0 && !paid))
        {
            throw new DomainException(DomainExceptionCode.RepairDeliveryBillingConflict,
                DomainExceptionMessage.RepairDeliveryBillingConflict);
        }
    }

    public static bool EnsureCanDeliverItem(RepairTicketItem? item)
    {
        if (item == null)
        {
            throw new DomainException(DomainExceptionCode.InvalidRepairDelivery,
                DomainExceptionMessage.InvalidRepairDelivery);
        }

        if (item.Status == RepairTicketItemStatus.COMPLETED
            && item.DeliveredToCustomerAt.HasValue)
        {
            return true;
        }

        if (item.Status == RepairTicketItemStatus.READY_FOR_PICKUP
            && !item.DeliveredToCustomerAt.HasValue)
        {
            return false;
        }

        throw new DomainException(DomainExceptionCode.RepairDeliveryConflict,
            DomainExceptionMessage.RepairDeliveryConflict);
    }

    public static bool IsTicketClosed(RepairTicketStatus status)
    {
        return status == RepairTicketStatus.COMPLETED || status == RepairTicketStatus.CANCELLED;
    }

    public static void EnsureCancelledItemCanBeDelivered(RepairTicketItem? item)
    {
        if (item == null)
        {
            throw new DomainException(DomainExceptionCode.InvalidCancelledRepairHandover,
                DomainExceptionMessage.InvalidCancelledRepairHandover);
        }

        bool validAmount = item.TotalAmount.HasValue && item.TotalAmount.Value == 0;
        if (item.Status != RepairTicketItemStatus.CANCELLED || !validAmount)
        {
            throw new DomainException(DomainExceptionCode.CancelledRepairHandoverConflict,
                DomainExceptionMessage.CancelledRepairHandoverConflict);
        }
    }
}

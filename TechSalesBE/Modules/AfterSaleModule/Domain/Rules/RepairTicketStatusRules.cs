using AfterSaleModule.Domain.Enums;

namespace AfterSaleModule.Domain.Rules;

internal static class RepairTicketStatusRules
{
    public static RepairTicketStatus GetStatus(List<(RepairTicketItemStatus Status, bool IsDelivered)> items)
    {
        if (items.Count == 0)
        {
            return RepairTicketStatus.CHECKING;
        }
        if (items.All(item => item.Status == RepairTicketItemStatus.CANCELLED && item.IsDelivered))
        {
            return RepairTicketStatus.CANCELLED;
        }
        if (items.All(IsClosed))
        {
            return RepairTicketStatus.COMPLETED;
        }
        if (items.All(item => IsClosed(item)
            || item.Status == RepairTicketItemStatus.READY_FOR_PICKUP
            || item.Status == RepairTicketItemStatus.CANCELLED))
        {
            return RepairTicketStatus.READY_FOR_PICKUP;
        }
        if (items.All(item => item.Status == RepairTicketItemStatus.CHECKING))
        {
            return RepairTicketStatus.CHECKING;
        }
        return RepairTicketStatus.IN_PROGRESS;
    }

    private static bool IsClosed((RepairTicketItemStatus Status, bool IsDelivered) item)
    {
        return item.IsDelivered && (item.Status == RepairTicketItemStatus.COMPLETED
            || item.Status == RepairTicketItemStatus.CANCELLED);
    }
}

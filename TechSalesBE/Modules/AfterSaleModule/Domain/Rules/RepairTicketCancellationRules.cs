using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Domain.Exceptions;
using CommonModule.Domain.Exceptions;

namespace AfterSaleModule.Domain.Rules;

internal static class RepairTicketCancellationRules
{
    public static bool ValidCancellationReason(string? reason)
    {
        return ReturnTicketRules.ValidReason(reason);
    }

    public static bool EnsureCanCancel(RepairTicketItem item, string? reason, Guid actorId)
    {
        if (!ValidCancellationReason(reason) || actorId == Guid.Empty)
        {
            throw new DomainException(DomainExceptionCode.InvalidRepairCancellation,
                DomainExceptionMessage.InvalidRepairCancellation);
        }

        string normalizedReason = reason!.Trim();
        if (item.Status == RepairTicketItemStatus.CANCELLED)
        {
            bool sameReason = string.Equals(item.CancellationReason, normalizedReason,
                StringComparison.Ordinal);
            if (sameReason && item.CancelledBy.HasValue && item.CancelledAt.HasValue)
            {
                return true;
            }

            throw new DomainException(DomainExceptionCode.RepairCancellationConflict,
                DomainExceptionMessage.RepairCancellationConflict);
        }

        bool canCancel = item.Status == RepairTicketItemStatus.CHECKING
            && !item.CustomerApprovedAt.HasValue
            && !item.CustomerApprovalRecordedBy.HasValue
            && !item.RepairFinishedAt.HasValue
            && !item.DeliveredToCustomerAt.HasValue;
        if (!canCancel)
        {
            throw new DomainException(DomainExceptionCode.RepairCancellationConflict,
                DomainExceptionMessage.RepairCancellationConflict);
        }
        return false;
    }
}

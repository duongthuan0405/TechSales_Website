using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Domain.ValueObjects;

namespace AfterSaleModule.Domain.Rules;

internal static class RepairTicketBillingRules
{
    public static RepairBillingAssessment Assess(List<RepairBillingItem>? items)
    {
        if (items == null || items.Count == 0)
        {
            return new RepairBillingAssessment(null, false,
                new List<RepairBillingItemAssessment>(),
                new List<RepairBillingReasonCode> { RepairBillingReasonCode.NoItems });
        }

        List<RepairBillingItemAssessment> itemAssessments = new List<RepairBillingItemAssessment>();
        List<RepairBillingReasonCode> reasons = new List<RepairBillingReasonCode>();
        bool allItemsValid = true;

        foreach (RepairBillingItem item in items)
        {
            List<RepairBillingReasonCode> itemReasons = AssessItem(item);
            bool itemIsValid = itemReasons.Count == 0;
            if (!itemIsValid)
            {
                allItemsValid = false;
                reasons.AddRange(itemReasons);
            }

            itemAssessments.Add(new RepairBillingItemAssessment(item.ItemId, item.Status,
                item.TotalAmount, itemIsValid, itemReasons));
        }

        if (!allItemsValid)
        {
            return new RepairBillingAssessment(null, false, itemAssessments, reasons);
        }

        long total = 0;
        try
        {
            foreach (RepairBillingItemAssessment item in itemAssessments)
            {
                total = checked(total + item.Amount!.Value);
            }
        }
        catch (OverflowException)
        {
            reasons.Add(RepairBillingReasonCode.TotalOverflow);
            return new RepairBillingAssessment(null, false, itemAssessments, reasons);
        }

        if (total > 0)
        {
            bool unfinished = items.Any(item => item.Status != RepairTicketItemStatus.CANCELLED
                && ((item.Status != RepairTicketItemStatus.READY_FOR_PICKUP && item.Status != RepairTicketItemStatus.COMPLETED)
                    || !item.RepairFinishedAt.HasValue));
            if (unfinished)
            {
                reasons.Add(RepairBillingReasonCode.RepairNotFinished);
                return new RepairBillingAssessment(null, false, itemAssessments, reasons);
            }
        }
        bool readyToPay = total > 0;
        return new RepairBillingAssessment(total, readyToPay, itemAssessments, reasons);
    }

    public static long? GetTotalAmount(List<RepairBillingItem>? items)
    {
        RepairBillingAssessment assessment = Assess(items);
        return assessment.AmountPayable;
    }

    private static List<RepairBillingReasonCode> AssessItem(RepairBillingItem item)
    {
        List<RepairBillingReasonCode> reasons = new List<RepairBillingReasonCode>();
        if (!Enum.IsDefined(item.Status))
        {
            reasons.Add(RepairBillingReasonCode.InvalidItemStatus);
        }

        if (!item.TotalAmount.HasValue)
        {
            reasons.Add(RepairBillingReasonCode.AmountNotFinalized);
        }
        else if (item.TotalAmount.Value < 0)
        {
            reasons.Add(RepairBillingReasonCode.NegativeAmount);
        }

        if (item.Status == RepairTicketItemStatus.CANCELLED)
        {
            if (item.TotalAmount != 0
                || item.CustomerApprovedAt.HasValue
                || item.CustomerApprovalRecordedBy.HasValue
                || item.RepairFinishedAt.HasValue)
            {
                reasons.Add(RepairBillingReasonCode.InvalidCancelledItem);
            }
            return reasons;
        }

        if (!item.RepairType.HasValue || !Enum.IsDefined(item.RepairType.Value))
        {
            reasons.Add(RepairBillingReasonCode.InvalidRepairType);
        }
        else if (item.TotalAmount.HasValue && item.TotalAmount.Value >= 0
            && !RepairTicketRules.ValidFee(item.RepairType.Value, item.TotalAmount))
        {
            reasons.Add(RepairBillingReasonCode.FeeTypeMismatch);
        }

        if (string.IsNullOrWhiteSpace(item.CheckingResult))
        {
            reasons.Add(RepairBillingReasonCode.CheckingResultMissing);
        }

        if (string.IsNullOrWhiteSpace(item.SolutionDescription))
        {
            reasons.Add(RepairBillingReasonCode.SolutionDescriptionMissing);
        }

        if (!item.CustomerApprovedAt.HasValue)
        {
            reasons.Add(RepairBillingReasonCode.CustomerApprovalMissing);
        }

        if (!item.CustomerApprovalRecordedBy.HasValue || item.CustomerApprovalRecordedBy.Value == Guid.Empty)
        {
            reasons.Add(RepairBillingReasonCode.CustomerApprovalActorMissing);
        }

        return reasons;
    }
}

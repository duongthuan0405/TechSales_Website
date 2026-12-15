using AfterSaleModule.Domain.Exceptions;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.ValueObjects;
using CommonModule.Domain.Exceptions;

namespace AfterSaleModule.Domain.Rules;

internal static class RepairTicketRules
{
    public static bool ValidContactName(string? value) => ReturnTicketRules.ValidContactName(value);

    public static bool ValidContactPhone(string? value) => ReturnTicketRules.ValidContactPhone(value);

    public static bool ValidOptionalText(string? value) => ReturnTicketRules.ValidContactNote(value);

    public static bool ValidItemText(string? value) => !string.IsNullOrWhiteSpace(value) && !value.Contains('\0');

    public static bool ValidId(Guid id) => id != Guid.Empty;

    public static bool ValidRepairType(string? value)
    {
        return string.Equals(value, nameof(RepairType.WARRANTY), StringComparison.Ordinal)
            || string.Equals(value, nameof(RepairType.REPAIR), StringComparison.Ordinal);
    }

    public static RepairType ParseRepairType(string? value)
    {
        if (string.Equals(value, nameof(RepairType.WARRANTY), StringComparison.Ordinal))
        {
            return RepairType.WARRANTY;
        }
        if (string.Equals(value, nameof(RepairType.REPAIR), StringComparison.Ordinal))
        {
            return RepairType.REPAIR;
        }

        throw new DomainException(DomainExceptionCode.InvalidRepairReview, DomainExceptionMessage.InvalidRepairReview);
    }

    public static bool ValidReviewDetails(RepairType repairType, string? checkingResult,
        string? solutionDescription, long? totalAmount)
    {
        bool validRepairType = Enum.IsDefined(repairType)
            && (repairType == RepairType.WARRANTY || repairType == RepairType.REPAIR);
        bool validTexts = ValidItemText(checkingResult) && ValidItemText(solutionDescription);
        bool validAmount = totalAmount.HasValue && totalAmount.Value >= 0;
        return validRepairType && validTexts && validAmount;
    }

    public static bool ValidReviewInput(string? repairType, string? checkingResult,
        string? solutionDescription, long? totalAmount)
    {
        if (!ValidRepairType(repairType))
        {
            return false;
        }

        RepairType parsedRepairType = ParseRepairType(repairType);
        return ValidReviewDetails(parsedRepairType, checkingResult, solutionDescription, totalAmount);
    }

    public static void EnsureCanReview(RepairTicketItem? item, RepairItemReview? review)
    {
        if (item == null || review == null)
        {
            throw new DomainException(DomainExceptionCode.InvalidRepairReview, DomainExceptionMessage.InvalidRepairReview);
        }
        if (item.Status != RepairTicketItemStatus.CHECKING || item.CustomerApprovedAt.HasValue)
        {
            throw new DomainException(DomainExceptionCode.RepairReviewConflict, DomainExceptionMessage.RepairReviewConflict);
        }
        if (!ValidReviewDetails(review.RepairType, review.CheckingResult,
            review.SolutionDescription, review.TotalAmount))
        {
            throw new DomainException(DomainExceptionCode.InvalidRepairReview, DomainExceptionMessage.InvalidRepairReview);
        }
    }

    public static RepairIntakeItemData ResolveUnit(AfterSaleSerialAssessment? assessment,
        string problemDescription, string receivedCondition)
    {
        if (assessment == null || assessment.Sale == null || !assessment.CanRepair)
        {
            throw new DomainException(DomainExceptionCode.RepairUnitUnavailable,
                assessment?.BlockingReason ?? DomainExceptionMessage.RepairUnitUnavailable);
        }

        return new RepairIntakeItemData(assessment.Sale.OrderId, assessment.Sale.CustomerId,
            assessment.ProductId, assessment.SerialNumber, problemDescription, receivedCondition);
    }

    public static Guid EnsureCanCreate(Guid createdBy, string? contactName, string? contactPhone,
        string? contactNote, string? note, List<RepairIntakeItemData>? items)
    {
        if (createdBy == Guid.Empty)
        {
            throw new DomainException(DomainExceptionCode.InvalidRepairIdentity, DomainExceptionMessage.InvalidRepairIdentity);
        }
        if (!ValidContactName(contactName) || !ValidContactPhone(contactPhone))
        {
            throw new DomainException(DomainExceptionCode.InvalidRepairContact, DomainExceptionMessage.InvalidRepairContact);
        }
        if (!ValidOptionalText(contactNote) || !ValidOptionalText(note))
        {
            throw new DomainException(DomainExceptionCode.InvalidRepairOptionalText, DomainExceptionMessage.InvalidRepairOptionalText);
        }
        if (items == null || items.Count == 0 || items.Any(item => item == null))
        {
            throw new DomainException(DomainExceptionCode.InvalidRepairItems, DomainExceptionMessage.InvalidRepairItems);
        }

        HashSet<(Guid ProductId, string Serial)> keys = new HashSet<(Guid ProductId, string Serial)>();
        Guid customerId = items[0].CustomerId;
        foreach (RepairIntakeItemData item in items)
        {
            EnsureValidItem(item);
            if (item.CustomerId != customerId)
            {
                throw new DomainException(DomainExceptionCode.RepairCustomerMismatch, DomainExceptionMessage.RepairCustomerMismatch);
            }
            if (!keys.Add((item.ProductId, item.SerialNumber.Trim())))
            {
                throw new DomainException(DomainExceptionCode.InvalidRepairItems, DomainExceptionMessage.InvalidRepairItems);
            }
        }
        return customerId;
    }

    public static void EnsureValidItem(Guid repairTicketId, RepairIntakeItemData? item)
    {
        if (repairTicketId == Guid.Empty)
        {
            throw new DomainException(DomainExceptionCode.InvalidRepairIdentity, DomainExceptionMessage.InvalidRepairIdentity);
        }
        EnsureValidItem(item);
    }

    public static void EnsureValidItem(RepairIntakeItemData? item)
    {
        if (item == null || item.OrderId == Guid.Empty || item.CustomerId == Guid.Empty
            || item.ProductId == Guid.Empty || !ReturnTicketRules.ValidSerial(item.SerialNumber)
            || !ValidItemText(item.ProblemDescription) || !ValidItemText(item.ReceivedCondition))
        {
            throw new DomainException(DomainExceptionCode.InvalidRepairItems, DomainExceptionMessage.InvalidRepairItems);
        }
    }
}

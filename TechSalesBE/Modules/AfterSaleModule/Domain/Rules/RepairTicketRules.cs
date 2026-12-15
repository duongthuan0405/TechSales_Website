using AfterSaleModule.Domain.Exceptions;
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

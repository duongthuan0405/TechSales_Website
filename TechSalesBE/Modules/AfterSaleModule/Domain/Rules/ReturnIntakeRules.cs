using AfterSaleModule.Domain.Constants;
using AfterSaleModule.Domain.Exceptions;
using AfterSaleModule.Domain.ValueObjects;
using CommonModule.Domain.Exceptions;

namespace AfterSaleModule.Domain.Rules;

internal static class ReturnIntakeRules
{
    public static bool ValidKeys(List<AfterSaleSerialKey>? keys)
    {
        if (keys == null || keys.Count < ReturnTicketLimits.MinimumItemCount)
        {
            return false;
        }
        HashSet<(Guid ProductId, string Serial)> distinct = new HashSet<(Guid ProductId, string Serial)>();
        foreach (AfterSaleSerialKey key in keys)
        {
            if (key == null || !ReturnTicketRules.ValidId(key.ProductId) || !ReturnTicketRules.ValidSerial(key.SerialNumber)
                || !distinct.Add((key.ProductId, key.SerialNumber.Trim())))
            {
                return false;
            }
        }
        return true;
    }

    public static List<AfterSaleSerialKey> NormalizeKeys(List<AfterSaleSerialKey> keys)
    {
        if (!ValidKeys(keys))
        {
            throw new DomainException(DomainExceptionCode.InvalidReturnItems, DomainExceptionMessage.InvalidReturnItems);
        }
        return keys.Select(key => new AfterSaleSerialKey(key.ProductId, key.SerialNumber.Trim()))
            .OrderBy(key => key.ProductId).ThenBy(key => key.SerialNumber, StringComparer.Ordinal).ToList();
    }

    public static ReturnIntakeUnit ResolveUnit(AfterSaleSerialAssessment? assessment)
    {
        if (assessment == null || assessment.Sale == null || !assessment.CanReturn)
        {
            throw new DomainException(DomainExceptionCode.ReturnUnitUnavailable,
                assessment?.BlockingReason ?? DomainExceptionMessage.ReturnUnitUnavailable);
        }
        return new ReturnIntakeUnit(assessment.Sale.OrderId, assessment.Sale.CustomerId, assessment.ProductId,
            assessment.SerialNumber, true, false, false);
    }
}

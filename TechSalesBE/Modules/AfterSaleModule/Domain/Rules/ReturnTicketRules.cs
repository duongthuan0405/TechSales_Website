using AfterSaleModule.Domain.Constants;
using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Domain.Exceptions;
using AfterSaleModule.Domain.ValueObjects;
using CommonModule.Domain.Exceptions;

namespace AfterSaleModule.Domain.Rules;

internal static class ReturnTicketRules
{
    public static bool ValidId(Guid id)
    {
        return id != Guid.Empty;
    }

    public static void EnsureId(Guid id)
    {
        if (!ValidId(id))
        {
            throw new DomainException(DomainExceptionCode.InvalidReturnIdentity, DomainExceptionMessage.InvalidReturnIdentity);
        }
    }

    public static bool ValidContactName(string? value)
    {
        return !string.IsNullOrWhiteSpace(value) && !value.Contains('\0')
            && value.Trim().EnumerateRunes().Count() <= AfterSaleFieldLimits.ContactNameLength;
    }

    public static bool ValidContactPhone(string? value)
    {
        return !string.IsNullOrWhiteSpace(value) && !value.Contains('\0')
            && value.Trim().EnumerateRunes().Count() <= AfterSaleFieldLimits.ContactPhoneLength;
    }

    public static void EnsureContact(string? name, string? phone)
    {
        if (!ValidContactName(name) || !ValidContactPhone(phone))
        {
            throw new DomainException(DomainExceptionCode.InvalidReturnContact, DomainExceptionMessage.InvalidReturnContact);
        }
    }

    public static bool ValidContactNote(string? value)
    {
        return value == null || !value.Contains('\0');
    }

    public static void EnsureContactNote(string? value)
    {
        if (!ValidContactNote(value))
        {
            throw new DomainException(DomainExceptionCode.InvalidReturnContact, DomainExceptionMessage.InvalidReturnContactNote);
        }
    }

    public static bool ValidReason(string? value)
    {
        return !string.IsNullOrWhiteSpace(value) && !value.Contains('\0');
    }

    public static void EnsureReason(string? value)
    {
        if (!ValidReason(value))
        {
            throw new DomainException(DomainExceptionCode.InvalidReturnReason, DomainExceptionMessage.InvalidReturnReason);
        }
    }

    public static string? NormalizeOptionalText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return value.Trim();
    }

    public static bool ValidSerial(string? value)
    {
        return !string.IsNullOrWhiteSpace(value) && !value.Contains('\0')
            && value.Trim().EnumerateRunes().Count() <= AfterSaleFieldLimits.SerialNumberLength;
    }

    public static void EnsureSerial(string? value)
    {
        if (!ValidSerial(value))
        {
            throw new DomainException(DomainExceptionCode.InvalidReturnSerial, DomainExceptionMessage.InvalidReturnSerial);
        }
    }

    public static void EnsureIntake(Guid orderId, Guid customerId, List<ReturnIntakeUnit> units)
    {
        EnsureId(orderId);
        EnsureId(customerId);
        if (units == null || units.Count < ReturnTicketLimits.MinimumItemCount)
        {
            throw new DomainException(DomainExceptionCode.InvalidReturnItems, DomainExceptionMessage.InvalidReturnItems);
        }

        HashSet<(Guid ProductId, string Serial)> keys = new HashSet<(Guid ProductId, string Serial)>();
        foreach (ReturnIntakeUnit unit in units)
        {
            if (unit == null)
            {
                throw new DomainException(DomainExceptionCode.InvalidReturnItems, DomainExceptionMessage.InvalidReturnItems);
            }
            EnsureId(unit.ProductId);
            EnsureSerial(unit.SerialNumber);
            if (!keys.Add((unit.ProductId, unit.SerialNumber.Trim())))
            {
                throw new DomainException(DomainExceptionCode.InvalidReturnItems, DomainExceptionMessage.InvalidReturnItems);
            }
            if (unit.OrderId != orderId || unit.CustomerId != customerId)
            {
                throw new DomainException(DomainExceptionCode.ReturnOrderMismatch, DomainExceptionMessage.ReturnOrderMismatch);
            }
            if (!unit.IsDelivered || unit.IsHeld || unit.IsAlreadyReturned)
            {
                throw new DomainException(DomainExceptionCode.ReturnUnitUnavailable, DomainExceptionMessage.ReturnUnitUnavailable);
            }
        }
    }

    public static void EnsureReview(ReturnItemReview review)
    {
        if (review == null)
        {
            throw new DomainException(DomainExceptionCode.InvalidReturnReview, DomainExceptionMessage.InvalidReturnReview);
        }
        EnsureId(review.ItemId);
        if (review.RefundAmount < ReturnTicketLimits.MinimumRefundAmount)
        {
            throw new DomainException(DomainExceptionCode.InvalidReturnAmount, DomainExceptionMessage.InvalidReturnAmount);
        }

        if (!ValidReviewDetails(review.Decision, review.CheckingDescription, review.StockDisposition)
            || (review.Decision == ReturnItemDecision.REJECTED && review.RefundAmount != ReturnTicketLimits.MinimumRefundAmount))
        {
            throw new DomainException(DomainExceptionCode.InvalidReturnReview, DomainExceptionMessage.InvalidReturnReview);
        }
    }

    public static bool ValidReviewDetails(ReturnItemDecision decision, string? description, ReturnStockDisposition? disposition)
    {
        if (!ValidContactNote(description))
        {
            return false;
        }
        bool accepted = decision == ReturnItemDecision.ACCEPTED && disposition.HasValue && Enum.IsDefined(disposition.Value);
        bool rejected = decision == ReturnItemDecision.REJECTED && !disposition.HasValue && ValidReason(description);
        return accepted || rejected;
    }

    public static void EnsureSelection(List<ReturnTicketItem> items, List<Guid> ids, bool requireAll)
    {
        if (ids == null)
        {
            throw new DomainException(DomainExceptionCode.InvalidReturnSelection, DomainExceptionMessage.InvalidReturnSelection);
        }
        HashSet<Guid> selected = ids.ToHashSet();
        bool invalid = ids.Count < ReturnTicketLimits.MinimumItemCount || selected.Count != ids.Count
            || ids.Any(id => !items.Any(item => item.Id == id));
        if (requireAll && ids.Count != items.Count)
        {
            invalid = true;
        }
        if (invalid)
        {
            throw new DomainException(DomainExceptionCode.InvalidReturnSelection, DomainExceptionMessage.InvalidReturnSelection);
        }
    }

    public static bool MatchesReview(ReturnTicketItem item, ReturnItemReview review)
    {
        return item.Id == review.ItemId && item.Decision == review.Decision
            && item.CheckingDescription == NormalizeOptionalText(review.CheckingDescription)
            && item.StockDisposition == review.StockDisposition && item.RefundAmount == review.RefundAmount;
    }

    public static void EnsureReviewTarget(Guid itemId, ReturnItemReview review)
    {
        if (review.ItemId != itemId)
        {
            throw new DomainException(DomainExceptionCode.InvalidReturnSelection, DomainExceptionMessage.InvalidReturnSelection);
        }
        EnsureReview(review);
    }

    public static bool IsHeldByStore(ReturnTicketItem item)
    {
        if (item.Decision == ReturnItemDecision.ACCEPTED)
        {
            return !item.InventoryProcessedAt.HasValue;
        }

        return !item.ReturnedToCustomerAt.HasValue;
    }
}

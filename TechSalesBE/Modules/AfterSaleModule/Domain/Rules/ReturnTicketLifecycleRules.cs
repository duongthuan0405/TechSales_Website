using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Domain.Exceptions;
using AfterSaleModule.Domain.ValueObjects;
using CommonModule.Domain.Exceptions;

namespace AfterSaleModule.Domain.Rules;

internal static class ReturnTicketLifecycleRules
{
    public static List<Guid> InventoryItemIds(List<ReturnTicketItem> items)
    {
        return items.Where(item => item.Decision == ReturnItemDecision.ACCEPTED).Select(item => item.Id).ToList();
    }

    public static List<ReturnTicketItem> RejectedItems(List<ReturnTicketItem> items)
    {
        return items.Where(item => item.Decision == ReturnItemDecision.REJECTED).ToList();
    }

    public static bool ValidHandoverIds(List<Guid>? ids)
    {
        return ids != null && ids.Count >= Constants.ReturnTicketLimits.MinimumItemCount
            && ids.All(ReturnTicketRules.ValidId) && ids.Distinct().Count() == ids.Count;
    }

    public static void EnsureReview(ReturnTicketStatus status, List<ReturnTicketItem> items, List<ReturnItemReview> reviews)
    {
        if (reviews == null || reviews.Any(review => review == null))
        {
            throw new DomainException(DomainExceptionCode.InvalidReturnReview, DomainExceptionMessage.InvalidReturnReview);
        }
        ReturnTicketRules.EnsureSelection(items, reviews.Select(review => review.ItemId).ToList(), requireAll: true);
        foreach (ReturnItemReview review in reviews)
        {
            ReturnTicketRules.EnsureReview(review);
        }

        if (status == ReturnTicketStatus.CHECKING)
        {
            return;
        }

        EnsureProcessingOrCompleted(status);
        if (!reviews.All(review => ReturnTicketRules.MatchesReview(items.Single(item => item.Id == review.ItemId), review)))
        {
            throw new DomainException(DomainExceptionCode.ReturnReviewConflict, DomainExceptionMessage.ReturnReviewConflict);
        }
    }

    public static void EnsureProcessingOrCompleted(ReturnTicketStatus status)
    {
        if (status != ReturnTicketStatus.PROCESSING && status != ReturnTicketStatus.COMPLETED)
        {
            throw new DomainException(DomainExceptionCode.InvalidReturnState, DomainExceptionMessage.InvalidReturnState);
        }
    }

    public static void EnsureInventoryItem(ReturnTicketItem item)
    {
        if (item.Decision != ReturnItemDecision.ACCEPTED || !item.StockDisposition.HasValue)
        {
            throw new DomainException(DomainExceptionCode.InvalidReturnSelection, DomainExceptionMessage.InvalidReturnSelection);
        }
    }

    public static void EnsureRejectedItems(List<ReturnTicketItem> items)
    {
        if (items.Any(item => item.Decision != ReturnItemDecision.REJECTED))
        {
            throw new DomainException(DomainExceptionCode.InvalidReturnSelection, DomainExceptionMessage.InvalidReturnSelection);
        }
    }

    public static void EnsureCustomerHandover(ReturnTicketItem item, bool cancelling)
    {
        bool allowed = item.Decision == ReturnItemDecision.REJECTED;
        if (cancelling)
        {
            allowed = item.Decision == ReturnItemDecision.PENDING;
        }
        if (!allowed)
        {
            throw new DomainException(DomainExceptionCode.InvalidReturnSelection, DomainExceptionMessage.InvalidReturnSelection);
        }
    }

    public static void EnsureCancellation(ReturnTicketStatus status, string? previousReason,
        string reason, bool allItemsReturned)
    {
        ReturnTicketRules.EnsureReason(reason);
        if (!allItemsReturned)
        {
            throw new DomainException(DomainExceptionCode.ReturnHandoverRequired, DomainExceptionMessage.ReturnHandoverRequired);
        }
        if (status == ReturnTicketStatus.CANCELLED)
        {
            if (previousReason != reason.Trim())
            {
                throw new DomainException(DomainExceptionCode.ReturnCancellationConflict, DomainExceptionMessage.ReturnCancellationConflict);
            }

            return;
        }
        if (status != ReturnTicketStatus.CHECKING)
        {
            throw new DomainException(DomainExceptionCode.InvalidReturnState, DomainExceptionMessage.InvalidReturnState);
        }
    }
}

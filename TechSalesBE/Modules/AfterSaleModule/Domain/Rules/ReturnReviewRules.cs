using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.Constants;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Domain.Exceptions;
using AfterSaleModule.Domain.ValueObjects;
using CommonModule.Domain.Exceptions;

namespace AfterSaleModule.Domain.Rules;

internal static class ReturnReviewRules
{
    public static bool ValidItem(ReturnReviewRequestItem? item)
    {
        if (item == null || !ReturnTicketRules.ValidId(item.ItemId)
            || (item.Decision != nameof(ReturnItemDecision.ACCEPTED) && item.Decision != nameof(ReturnItemDecision.REJECTED)))
        {
            return false;
        }
        ReturnStockDisposition? disposition = null;
        if (item.StockDisposition != null)
        {
            if (item.StockDisposition != nameof(ReturnStockDisposition.IN_STOCK) && item.StockDisposition != nameof(ReturnStockDisposition.DAMAGED))
            {
                return false;
            }
            disposition = Enum.Parse<ReturnStockDisposition>(item.StockDisposition);
        }
        return ReturnTicketRules.ValidReviewDetails(Enum.Parse<ReturnItemDecision>(item.Decision), item.CheckingDescription, disposition);
    }

    public static bool ValidItems(List<ReturnReviewRequestItem>? items)
    {
        return items != null && items.Count >= ReturnTicketLimits.MinimumItemCount && items.All(ValidItem)
            && items.Select(item => item.ItemId).Distinct().Count() == items.Count;
    }

    public static void EnsureRequest(ReturnTicket ticket, List<ReturnReviewRequestItem> requests)
    {
        if (!ValidItems(requests))
        {
            throw new DomainException(DomainExceptionCode.InvalidReturnReview, DomainExceptionMessage.InvalidReturnReview);
        }
        ReturnTicketRules.EnsureSelection(ticket.Items, requests.Select(item => item.ItemId).ToList(), requireAll: true);
        if (ticket.Status != ReturnTicketStatus.CHECKING)
        {
            ReturnTicketLifecycleRules.EnsureProcessingOrCompleted(ticket.Status);
        }
    }

    public static bool RequiresPricing(ReturnTicket ticket, List<ReturnReviewRequestItem> requests)
    {
        return ticket.Status == ReturnTicketStatus.CHECKING && requests.Any(item => item.Decision == nameof(ReturnItemDecision.ACCEPTED));
    }

    public static List<ReturnItemReview> BuildReviews(ReturnTicket ticket, List<ReturnReviewRequestItem> requests, ReturnOrderPricing? pricing)
    {
        EnsureRequest(ticket, requests);
        List<ReturnUnitAmount> amounts = new List<ReturnUnitAmount>();
        if (RequiresPricing(ticket, requests))
        {
            amounts = ReturnRefundAllocationRules.Allocate(pricing, ticket.OrderId, ticket.CustomerId);
        }
        List<ReturnItemReview> reviews = new List<ReturnItemReview>();
        foreach (ReturnReviewRequestItem request in requests)
        {
            ReturnTicketItem item = ticket.Items.Single(item => item.Id == request.ItemId);
            long amount = 0;
            if (ticket.Status != ReturnTicketStatus.CHECKING && request.Decision == nameof(ReturnItemDecision.ACCEPTED))
            {
                // Retry compares requested terms against the persisted approval; original pricing is not read again.
                amount = item.RefundAmount ?? 0;
            }
            else if (request.Decision == nameof(ReturnItemDecision.ACCEPTED))
            {
                ReturnUnitAmount? allocated = amounts.SingleOrDefault(unit => unit.ProductId == item.ProductId && unit.SerialNumber == item.SerialNumber);
                if (allocated == null)
                {
                    throw new DomainException(DomainExceptionCode.ReturnPricingUnavailable, DomainExceptionMessage.ReturnPricingUnavailable);
                }
                amount = allocated.Amount;
            }
            ReturnStockDisposition? disposition = null;
            if (request.StockDisposition != null)
            {
                disposition = Enum.Parse<ReturnStockDisposition>(request.StockDisposition);
            }
            reviews.Add(new ReturnItemReview(item.Id, Enum.Parse<ReturnItemDecision>(request.Decision), request.CheckingDescription, disposition, amount));
        }
        return reviews;
    }
}

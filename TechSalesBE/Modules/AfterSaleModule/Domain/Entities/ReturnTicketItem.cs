using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Domain.Rules;
using AfterSaleModule.Domain.ValueObjects;

namespace AfterSaleModule.Domain.Entities;

// Immutable items keep callers from changing the aggregate through Items or a retained reference.
internal sealed class ReturnTicketItem
{
    public Guid Id { get; }
    public Guid ReturnTicketId { get; }
    public Guid ProductId { get; }
    public string SerialNumber { get; }
    public ReturnItemDecision Decision { get; }
    public string? CheckingDescription { get; }
    public long? RefundAmount { get; }
    public ReturnStockDisposition? StockDisposition { get; }
    public DateTimeOffset? InventoryProcessedAt { get; }
    public DateTimeOffset? ReturnedToCustomerAt { get; }
    public Guid? InventoryProcessedBy { get; }
    public Guid? ReturnedToCustomerBy { get; }
    public bool IsHeldByStore => ReturnTicketRules.IsHeldByStore(this);

    private ReturnTicketItem(Guid id, Guid returnTicketId, Guid productId, string serialNumber,
        ReturnItemDecision decision, string? checkingDescription, long? refundAmount,
        ReturnStockDisposition? stockDisposition, DateTimeOffset? inventoryProcessedAt,
        DateTimeOffset? returnedToCustomerAt, Guid? inventoryProcessedBy = null,
        Guid? returnedToCustomerBy = null)
    {
        Id = id;
        ReturnTicketId = returnTicketId;
        ProductId = productId;
        SerialNumber = serialNumber;
        Decision = decision;
        CheckingDescription = checkingDescription;
        RefundAmount = refundAmount;
        StockDisposition = stockDisposition;
        InventoryProcessedAt = inventoryProcessedAt;
        ReturnedToCustomerAt = returnedToCustomerAt;
        InventoryProcessedBy = inventoryProcessedBy;
        ReturnedToCustomerBy = returnedToCustomerBy;
    }

    public static ReturnTicketItem Create(Guid ticketId, Guid productId, string serialNumber)
    {
        ReturnTicketRules.EnsureId(ticketId);
        ReturnTicketRules.EnsureId(productId);
        ReturnTicketRules.EnsureSerial(serialNumber);
        return new ReturnTicketItem(Guid.NewGuid(), ticketId, productId, serialNumber.Trim(),
            ReturnItemDecision.PENDING, null, null, null, null, null);
    }

    internal static ReturnTicketItem Restore(Guid id, Guid ticketId, Guid productId, string serialNumber,
        ReturnItemDecision decision, string? checkingDescription, long? refundAmount,
        ReturnStockDisposition? stockDisposition, DateTimeOffset? inventoryProcessedAt, DateTimeOffset? returnedToCustomerAt,
        Guid? inventoryProcessedBy = null, Guid? returnedToCustomerBy = null)
    {
        return new ReturnTicketItem(id, ticketId, productId, serialNumber, decision, checkingDescription,
            refundAmount, stockDisposition, inventoryProcessedAt, returnedToCustomerAt,
            inventoryProcessedBy, returnedToCustomerBy);
    }

    internal ReturnTicketItem WithReview(ReturnItemReview review)
    {
        ReturnTicketRules.EnsureReviewTarget(Id, review);
        return new ReturnTicketItem(Id, ReturnTicketId, ProductId, SerialNumber, review.Decision,
            ReturnTicketRules.NormalizeOptionalText(review.CheckingDescription), review.RefundAmount,
            review.StockDisposition, InventoryProcessedAt, ReturnedToCustomerAt,
            InventoryProcessedBy, ReturnedToCustomerBy);
    }

    internal ReturnTicketItem WithInventoryProcessed(DateTimeOffset now, Guid? actorId = null)
    {
        ReturnTicketLifecycleRules.EnsureInventoryItem(this);
        if (InventoryProcessedAt.HasValue)
        {
            return this;
        }

        return new ReturnTicketItem(Id, ReturnTicketId, ProductId, SerialNumber, Decision,
            CheckingDescription, RefundAmount, StockDisposition, now.ToUniversalTime(), ReturnedToCustomerAt,
            actorId, ReturnedToCustomerBy);
    }

    internal ReturnTicketItem WithCustomerHandover(DateTimeOffset now, bool cancelling = false,
        Guid? actorId = null)
    {
        ReturnTicketLifecycleRules.EnsureCustomerHandover(this, cancelling);
        if (ReturnedToCustomerAt.HasValue)
        {
            return this;
        }

        return new ReturnTicketItem(Id, ReturnTicketId, ProductId, SerialNumber, Decision,
            CheckingDescription, RefundAmount, StockDisposition, InventoryProcessedAt, now.ToUniversalTime(),
            InventoryProcessedBy, actorId);
    }
}

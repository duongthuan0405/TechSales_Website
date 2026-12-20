using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Domain.Rules;
using AfterSaleModule.Domain.ValueObjects;

namespace AfterSaleModule.Domain.Entities;

internal sealed class ReturnTicket
{
    private readonly List<ReturnTicketItem> _items = new List<ReturnTicketItem>();

    public Guid Id { get; }
    public Guid OrderId { get; }
    public Guid CustomerId { get; }
    public string ContactName { get; }
    public string ContactPhone { get; }
    public string? ContactNote { get; }
    public Guid CreatedBy { get; }
    public string ReasonDescription { get; }
    public DateTimeOffset CreatedAt { get; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public ReturnTicketStatus Status { get; private set; }
    public Guid? ReviewedBy { get; private set; }
    public DateTimeOffset? ReviewedAt { get; private set; }
    public string? CancellationReason { get; private set; }
    public Guid? CancelledBy { get; private set; }
    public DateTimeOffset? CancelledAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public Guid? CompletedBy { get; private set; }
    public List<ReturnTicketItem> Items => _items.ToList();
    public long? ApprovedRefundAmount => ReturnTicketBillingRules.GetApprovedRefundAmount(_items);
    public bool ReadyForRefund => ReturnTicketBillingRules.ReadyForRefund(Status, _items);

    private ReturnTicket(Guid id, Guid orderId, Guid customerId, Guid createdBy,
        string reasonDescription, string contactName, string contactPhone, string? contactNote, DateTimeOffset now)
    {
        Id = id;
        OrderId = orderId;
        CustomerId = customerId;
        CreatedBy = createdBy;
        ReasonDescription = reasonDescription;
        ContactName = contactName;
        ContactPhone = contactPhone;
        ContactNote = contactNote;
        CreatedAt = now.ToUniversalTime();
        UpdatedAt = CreatedAt;
        Status = ReturnTicketStatus.CHECKING;
    }

    public static ReturnTicket Create(Guid orderId, Guid customerId, Guid createdBy,
        string reasonDescription, string contactName, string contactPhone, string? contactNote,
        List<ReturnIntakeUnit> units, DateTimeOffset now)
    {
        ReturnTicketRules.EnsureId(createdBy);
        ReturnTicketRules.EnsureContact(contactName, contactPhone);
        ReturnTicketRules.EnsureContactNote(contactNote);
        ReturnTicketRules.EnsureReason(reasonDescription);
        ReturnTicketRules.EnsureIntake(orderId, customerId, units);

        ReturnTicket ticket = new ReturnTicket(Guid.NewGuid(), orderId, customerId, createdBy,
            reasonDescription.Trim(), contactName.Trim(), contactPhone.Trim(),
            ReturnTicketRules.NormalizeOptionalText(contactNote), now);
        foreach (ReturnIntakeUnit unit in units)
        {
            ticket._items.Add(ReturnTicketItem.Create(ticket.Id, unit.ProductId, unit.SerialNumber));
        }

        return ticket;
    }

    internal static ReturnTicket Restore(Guid id, Guid orderId, Guid customerId, Guid createdBy,
        string reasonDescription, string contactName, string contactPhone, string? contactNote,
        DateTimeOffset createdAt, DateTimeOffset updatedAt, ReturnTicketStatus status,
        Guid? reviewedBy, DateTimeOffset? reviewedAt, DateTimeOffset? completedAt, List<ReturnTicketItem> items,
        string? cancellationReason = null, Guid? cancelledBy = null, DateTimeOffset? cancelledAt = null,
        Guid? completedBy = null)
    {
        ReturnTicket ticket = new ReturnTicket(id, orderId, customerId, createdBy,
            reasonDescription, contactName, contactPhone, contactNote, createdAt);
        ticket.UpdatedAt = updatedAt;
        ticket.Status = status;
        ticket.ReviewedBy = reviewedBy;
        ticket.ReviewedAt = reviewedAt;
        ticket.CompletedAt = completedAt;
        ticket.CancellationReason = cancellationReason;
        ticket.CancelledBy = cancelledBy;
        ticket.CancelledAt = cancelledAt;
        ticket.CompletedBy = completedBy;
        ticket._items.AddRange(items);
        return ticket;
    }

    public void Review(List<ReturnItemReview> reviews, Guid reviewedBy, DateTimeOffset now)
    {
        ReturnTicketRules.EnsureId(reviewedBy);
        ReturnTicketLifecycleRules.EnsureReview(Status, _items, reviews);
        if (Status != ReturnTicketStatus.CHECKING)
        {
            return;
        }

        Dictionary<Guid, ReturnItemReview> byId = reviews.ToDictionary(review => review.ItemId);
        List<ReturnTicketItem> reviewed = _items.Select(item => item.WithReview(byId[item.Id])).ToList();
        // Validate the full amount before changing any aggregate state.
        ReturnTicketBillingRules.GetApprovedRefundAmount(reviewed);
        _items.Clear();
        _items.AddRange(reviewed);
        Status = ReturnTicketStatus.PROCESSING;
        ReviewedBy = reviewedBy;
        ReviewedAt = now.ToUniversalTime();
        UpdatedAt = ReviewedAt.Value;
    }

    // Called only after the Inventory provider acknowledges the operation for this item ID.
    public void MarkInventoryProcessed(Guid itemId, DateTimeOffset now, Guid? actorId = null)
    {
        ReturnTicketLifecycleRules.EnsureProcessingOrCompleted(Status);
        ReturnTicketRules.EnsureSelection(_items, new List<Guid> { itemId }, requireAll: false);
        int index = _items.FindIndex(item => item.Id == itemId);
        ReturnTicketItem item = _items[index];
        ReturnTicketLifecycleRules.EnsureInventoryItem(item);
        if (item.InventoryProcessedAt.HasValue)
        {
            return;
        }

        _items[index] = item.WithInventoryProcessed(now, actorId);
        UpdatedAt = now.ToUniversalTime();
    }

    public void DeliverRejectedItems(List<Guid> itemIds, DateTimeOffset now, Guid? actorId = null)
    {
        ReturnTicketLifecycleRules.EnsureProcessingOrCompleted(Status);
        ReturnTicketRules.EnsureSelection(_items, itemIds, requireAll: false);
        List<ReturnTicketItem> selected = _items.Where(item => itemIds.Contains(item.Id)).ToList();
        ReturnTicketLifecycleRules.EnsureRejectedItems(selected);
        if (selected.All(item => item.ReturnedToCustomerAt.HasValue))
        {
            return;
        }

        List<ReturnTicketItem> updated = _items.Select(item =>
            itemIds.Contains(item.Id) ? item.WithCustomerHandover(now, actorId: actorId) : item).ToList();
        _items.Clear();
        _items.AddRange(updated);
        UpdatedAt = now.ToUniversalTime();
    }

    public void Cancel(string reason, Guid cancelledBy, bool allItemsReturned, DateTimeOffset now)
    {
        ReturnTicketRules.EnsureId(cancelledBy);
        ReturnTicketLifecycleRules.EnsureCancellation(Status, CancellationReason, reason, allItemsReturned);
        if (Status == ReturnTicketStatus.CANCELLED)
        {
            return;
        }

        List<ReturnTicketItem> returned = _items.Select(item => item.WithCustomerHandover(now, cancelling: true,
            actorId: cancelledBy)).ToList();
        _items.Clear();
        _items.AddRange(returned);
        CancellationReason = reason.Trim();
        CancelledBy = cancelledBy;
        CancelledAt = now.ToUniversalTime();
        UpdatedAt = CancelledAt.Value;
        Status = ReturnTicketStatus.CANCELLED;
    }

    public bool TryCompleteWithoutRefund(DateTimeOffset now)
    {
        return TryComplete(now, 0);
    }

    public bool TryComplete(DateTimeOffset now, long successfulRefundAmount, Guid? actorId = null)
    {
        ReturnTicketLifecycleRules.EnsureProcessingOrCompleted(Status);
        if (Status == ReturnTicketStatus.COMPLETED)
        {
            return true;
        }
        if (!ReturnTicketBillingRules.CanComplete(_items, successfulRefundAmount))
        {
            return false;
        }

        Status = ReturnTicketStatus.COMPLETED;
        CompletedAt = now.ToUniversalTime();
        CompletedBy = actorId;
        UpdatedAt = CompletedAt.Value;
        return true;
    }
}

using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Domain.Exceptions;
using AfterSaleModule.Domain.Rules;
using AfterSaleModule.Domain.ValueObjects;
using CommonModule.Domain.Exceptions;

namespace AfterSaleModule.Domain.Entities;

internal sealed class RepairTicket
{
    private readonly List<RepairTicketItem> _items = new List<RepairTicketItem>();

    public Guid Id { get; }
    public Guid CustomerId { get; }
    public string ContactName { get; }
    public string ContactPhone { get; }
    public string? ContactNote { get; }
    public Guid CreatedBy { get; }
    public string? Note { get; }
    public DateTimeOffset CreatedAt { get; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public List<RepairTicketItem> Items => _items.ToList();
    public RepairTicketStatus Status => RepairTicketStatusRules.GetStatus(
        _items.Select(item => (item.Status, item.DeliveredToCustomerAt.HasValue)).ToList());

    private RepairTicket(Guid id, Guid customerId, string contactName, string contactPhone,
        string? contactNote, Guid createdBy, string? note, DateTimeOffset now)
    {
        Id = id;
        CustomerId = customerId;
        ContactName = contactName.Trim();
        ContactPhone = contactPhone.Trim();
        ContactNote = ReturnTicketRules.NormalizeOptionalText(contactNote);
        CreatedBy = createdBy;
        Note = ReturnTicketRules.NormalizeOptionalText(note);
        CreatedAt = now.ToUniversalTime();
        UpdatedAt = CreatedAt;
    }

    internal static RepairTicket Create(Guid createdBy, string? contactName, string? contactPhone,
        string? contactNote, string? note, List<RepairIntakeItemData> items, DateTimeOffset now)
    {
        Guid customerId = RepairTicketRules.EnsureCanCreate(createdBy, contactName, contactPhone,
            contactNote, note, items);
        RepairTicket ticket = new RepairTicket(Guid.NewGuid(), customerId, contactName!, contactPhone!,
            contactNote, createdBy, note, now);
        foreach (RepairIntakeItemData item in items)
        {
            ticket._items.Add(RepairTicketItem.Create(ticket.Id, item, now));
        }
        return ticket;
    }

    internal static RepairTicket Restore(Guid id, Guid customerId, string contactName,
        string contactPhone, string? contactNote, Guid createdBy, string? note,
        DateTimeOffset createdAt, DateTimeOffset updatedAt, DateTimeOffset? completedAt,
        List<RepairTicketItem> items)
    {
        RepairTicket ticket = new RepairTicket(id, customerId, contactName, contactPhone,
            contactNote, createdBy, note, createdAt);
        ticket.UpdatedAt = updatedAt.ToUniversalTime();
        ticket.CompletedAt = completedAt?.ToUniversalTime();
        ticket._items.AddRange(items);
        return ticket;
    }

    internal RepairTicketItem ReviewItem(Guid itemId, RepairItemReview review, DateTimeOffset now,
        Guid? actorId = null)
    {
        if (itemId == Guid.Empty)
        {
            throw new DomainException(DomainExceptionCode.InvalidRepairReview,
                DomainExceptionMessage.InvalidRepairReview);
        }

        int itemIndex = _items.FindIndex(item => item.Id == itemId);
        if (itemIndex < 0)
        {
            throw new DomainException(DomainExceptionCode.InvalidRepairReview,
                DomainExceptionMessage.InvalidRepairReview);
        }

        RepairTicketItem reviewedItem = _items[itemIndex].WithReview(review, now, actorId);
        _items[itemIndex] = reviewedItem;
        UpdatedAt = now.ToUniversalTime();
        return reviewedItem;
    }

    internal RepairTicketItem ApproveQuote(Guid itemId, Guid actorId, DateTimeOffset now)
    {
        if (itemId == Guid.Empty)
        {
            throw new DomainException(DomainExceptionCode.InvalidRepairReview,
                DomainExceptionMessage.InvalidRepairReview);
        }

        int itemIndex = _items.FindIndex(item => item.Id == itemId);
        if (itemIndex < 0)
        {
            throw new DomainException(DomainExceptionCode.InvalidRepairReview,
                DomainExceptionMessage.InvalidRepairReview);
        }

        RepairTicketItem existingItem = _items[itemIndex];
        RepairTicketItem approvedItem = existingItem.ApproveQuote(actorId, now);
        if (!ReferenceEquals(existingItem, approvedItem))
        {
            _items[itemIndex] = approvedItem;
            UpdatedAt = now.ToUniversalTime();
        }
        return approvedItem;
    }

    internal RepairTicketItem StartRepairItem(Guid itemId, DateTimeOffset now, Guid? actorId = null)
    {
        if (itemId == Guid.Empty)
        {
            throw new DomainException(DomainExceptionCode.InvalidRepairReview,
                DomainExceptionMessage.InvalidRepairReview);
        }

        int itemIndex = _items.FindIndex(item => item.Id == itemId);
        if (itemIndex < 0)
        {
            throw new DomainException(DomainExceptionCode.InvalidRepairReview,
                DomainExceptionMessage.InvalidRepairReview);
        }

        RepairTicketItem existingItem = _items[itemIndex];
        RepairTicketItem startedItem = existingItem.StartRepair(now, actorId);
        if (!ReferenceEquals(existingItem, startedItem))
        {
            _items[itemIndex] = startedItem;
            UpdatedAt = now.ToUniversalTime();
        }
        return startedItem;
    }

    internal RepairTicketItem FinishRepairItem(Guid itemId, string? solutionDescription,
        DateTimeOffset now, Guid? actorId = null)
    {
        if (itemId == Guid.Empty)
        {
            throw new DomainException(DomainExceptionCode.InvalidRepairFinish,
                DomainExceptionMessage.InvalidRepairFinish);
        }

        int itemIndex = _items.FindIndex(item => item.Id == itemId);
        if (itemIndex < 0)
        {
            throw new DomainException(DomainExceptionCode.InvalidRepairFinish,
                DomainExceptionMessage.InvalidRepairFinish);
        }

        RepairTicketItem existingItem = _items[itemIndex];
        RepairTicketItem finishedItem = existingItem.FinishRepair(solutionDescription, now, actorId);
        if (!ReferenceEquals(existingItem, finishedItem))
        {
            _items[itemIndex] = finishedItem;
            UpdatedAt = now.ToUniversalTime();
        }
        return finishedItem;
    }

    internal RepairTicketItem CancelRepairItem(Guid itemId, string? cancellationReason,
        Guid cancelledBy, bool returnedToCustomer, DateTimeOffset now)
    {
        if (itemId == Guid.Empty)
        {
            throw new DomainException(DomainExceptionCode.InvalidRepairCancellation,
                DomainExceptionMessage.InvalidRepairCancellation);
        }

        int itemIndex = _items.FindIndex(item => item.Id == itemId);
        if (itemIndex < 0)
        {
            throw new DomainException(DomainExceptionCode.InvalidRepairCancellation,
                DomainExceptionMessage.InvalidRepairCancellation);
        }

        RepairTicketItem existingItem = _items[itemIndex];
        RepairTicketItem cancelledItem = existingItem.Cancel(cancellationReason, cancelledBy,
            returnedToCustomer, now);
        if (!ReferenceEquals(existingItem, cancelledItem))
        {
            _items[itemIndex] = cancelledItem;
            UpdatedAt = now.ToUniversalTime();
            if (RepairTicketDeliveryRules.IsTicketClosed(Status) && !CompletedAt.HasValue)
            {
                CompletedAt = UpdatedAt;
            }
        }

        return cancelledItem;
    }

    internal List<RepairTicketItem> DeliverItems(List<Guid>? itemIds, DateTimeOffset now,
        Guid? actorId = null)
    {
        RepairTicketDeliveryRules.EnsureValidSelection(itemIds, _items);

        List<RepairTicketItem> selectedItems = itemIds!
            .Select(itemId => _items.Single(item => item.Id == itemId))
            .ToList();
        foreach (RepairTicketItem item in selectedItems)
        {
            RepairTicketDeliveryRules.EnsureCanDeliverItem(item);
        }

        DateTimeOffset timestamp = now.ToUniversalTime();
        List<RepairTicketItem> deliveredItems = new List<RepairTicketItem>();
        bool changed = false;
        foreach (RepairTicketItem existingItem in selectedItems)
        {
            RepairTicketItem deliveredItem = existingItem.Deliver(timestamp, actorId);
            if (!ReferenceEquals(existingItem, deliveredItem))
            {
                int itemIndex = _items.FindIndex(item => item.Id == deliveredItem.Id);
                _items[itemIndex] = deliveredItem;
                changed = true;
            }

            deliveredItems.Add(deliveredItem);
        }

        if (changed)
        {
            UpdatedAt = timestamp;
        }

        if (RepairTicketDeliveryRules.IsTicketClosed(Status) && !CompletedAt.HasValue)
        {
            CompletedAt = timestamp;
            UpdatedAt = timestamp;
        }

        return deliveredItems;
    }

    internal List<RepairTicketItem> DeliverCancelledItems(List<Guid>? itemIds, DateTimeOffset now,
        Guid? actorId = null)
    {
        RepairTicketDeliveryRules.EnsureValidSelection(itemIds, _items);

        List<RepairTicketItem> selectedItems = itemIds!
            .Select(itemId => _items.Single(item => item.Id == itemId))
            .ToList();
        foreach (RepairTicketItem item in selectedItems)
        {
            RepairTicketDeliveryRules.EnsureCancelledItemCanBeDelivered(item);
        }

        DateTimeOffset timestamp = now.ToUniversalTime();
        List<RepairTicketItem> deliveredItems = new List<RepairTicketItem>();
        bool changed = false;
        foreach (RepairTicketItem existingItem in selectedItems)
        {
            RepairTicketItem deliveredItem = existingItem.DeliverCancelled(timestamp, actorId);
            if (!ReferenceEquals(existingItem, deliveredItem))
            {
                int itemIndex = _items.FindIndex(item => item.Id == deliveredItem.Id);
                _items[itemIndex] = deliveredItem;
                changed = true;
            }

            deliveredItems.Add(deliveredItem);
        }

        if (changed)
        {
            UpdatedAt = timestamp;
            if (RepairTicketDeliveryRules.IsTicketClosed(Status) && !CompletedAt.HasValue)
            {
                CompletedAt = timestamp;
            }
        }

        return deliveredItems;
    }
}

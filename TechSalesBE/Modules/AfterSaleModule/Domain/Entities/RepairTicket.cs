using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Domain.Rules;
using AfterSaleModule.Domain.ValueObjects;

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
    public DateTimeOffset UpdatedAt { get; }
    public DateTimeOffset? CompletedAt { get; }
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
}

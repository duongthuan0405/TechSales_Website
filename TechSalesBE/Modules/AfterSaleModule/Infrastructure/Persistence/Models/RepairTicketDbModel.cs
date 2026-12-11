using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Domain.Rules;

namespace AfterSaleModule.Infrastructure.Persistence.Models;

internal sealed class RepairTicketDbModel
{
    public Guid Id { get; set; }
    public Guid CustomerId { get; set; }
    public string ContactName { get; set; } = string.Empty;
    public string ContactPhone { get; set; } = string.Empty;
    public string? ContactNote { get; set; }
    public Guid CreatedBy { get; set; }
    public string? Note { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }

    public List<RepairTicketItemDbModel> Items { get; set; } = new List<RepairTicketItemDbModel>();

    // Load all Items before reading aggregate progress. This value is not stored in the database.
    public RepairTicketStatus Status => RepairTicketStatusRules.GetStatus(
        Items.Select(item => (item.Status, item.DeliveredToCustomerAt.HasValue)).ToList());
}

using AfterSaleModule.Domain.Enums;

namespace AfterSaleModule.Infrastructure.Persistence.Models;

internal sealed class ReturnTicketDbModel
{
    public Guid Id { get; set; }
    public Guid OrderId { get; set; }
    public Guid CustomerId { get; set; }
    public string ContactName { get; set; } = string.Empty;
    public string ContactPhone { get; set; } = string.Empty;
    public string? ContactNote { get; set; }
    public Guid CreatedBy { get; set; }
    public ReturnTicketStatus Status { get; set; } = ReturnTicketStatus.CHECKING;
    public string ReasonDescription { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public Guid? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public Guid? CompletedBy { get; set; }
    public string? CancellationReason { get; set; }
    public Guid? CancelledBy { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public List<ReturnTicketItemDbModel> Items { get; set; } = new List<ReturnTicketItemDbModel>();
}

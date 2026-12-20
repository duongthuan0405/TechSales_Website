using AfterSaleModule.Domain.Enums;

namespace AfterSaleModule.Infrastructure.Persistence.Models;

internal sealed class RepairTicketItemDbModel
{
    public Guid Id { get; set; }
    public Guid RepairTicketId { get; set; }
    public Guid OrderId { get; set; }
    public Guid ProductId { get; set; }
    public string SerialNumber { get; set; } = string.Empty;
    public RepairTicketItemStatus Status { get; set; } = RepairTicketItemStatus.CHECKING;
    public string ProblemDescription { get; set; } = string.Empty;
    public string ReceivedCondition { get; set; } = string.Empty;
    public RepairType? RepairType { get; set; }
    public string? CheckingResult { get; set; }
    public string? SolutionDescription { get; set; }
    public long? TotalAmount { get; set; }
    public DateTimeOffset? CustomerApprovedAt { get; set; }
    public Guid? CustomerApprovalRecordedBy { get; set; }
    public DateTimeOffset? RepairFinishedAt { get; set; }
    public DateTimeOffset? DeliveredToCustomerAt { get; set; }
    public string? CancellationReason { get; set; }
    public Guid? CancelledBy { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid? ReviewedBy { get; set; }
    public Guid? StartedBy { get; set; }
    public Guid? FinishedBy { get; set; }
    public Guid? DeliveredBy { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }

    public RepairTicketDbModel RepairTicket { get; set; } = null!;
}

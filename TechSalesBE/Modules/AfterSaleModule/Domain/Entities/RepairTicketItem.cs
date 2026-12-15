using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Domain.Rules;
using AfterSaleModule.Domain.ValueObjects;

namespace AfterSaleModule.Domain.Entities;

internal sealed class RepairTicketItem
{
    public Guid Id { get; }
    public Guid RepairTicketId { get; }
    public Guid OrderId { get; }
    public Guid ProductId { get; }
    public string SerialNumber { get; }
    public RepairTicketItemStatus Status { get; }
    public string ProblemDescription { get; }
    public string ReceivedCondition { get; }
    public RepairType? RepairType { get; }
    public string? CheckingResult { get; }
    public string? SolutionDescription { get; }
    public long? TotalAmount { get; }
    public DateTimeOffset? CustomerApprovedAt { get; }
    public Guid? CustomerApprovalRecordedBy { get; }
    public DateTimeOffset? RepairFinishedAt { get; }
    public DateTimeOffset? DeliveredToCustomerAt { get; }
    public DateTimeOffset UpdatedAt { get; }

    private RepairTicketItem(Guid id, Guid repairTicketId, RepairIntakeItemData data, DateTimeOffset now)
    {
        Id = id;
        RepairTicketId = repairTicketId;
        OrderId = data.OrderId;
        ProductId = data.ProductId;
        SerialNumber = data.SerialNumber.Trim();
        Status = RepairTicketItemStatus.CHECKING;
        ProblemDescription = data.ProblemDescription.Trim();
        ReceivedCondition = data.ReceivedCondition.Trim();
        UpdatedAt = now.ToUniversalTime();
    }

    internal static RepairTicketItem Create(Guid repairTicketId, RepairIntakeItemData data, DateTimeOffset now)
    {
        RepairTicketRules.EnsureValidItem(repairTicketId, data);
        return new RepairTicketItem(Guid.NewGuid(), repairTicketId, data, now);
    }
}

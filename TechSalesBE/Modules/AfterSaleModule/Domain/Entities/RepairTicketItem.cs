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

    private RepairTicketItem(Guid id, Guid repairTicketId, Guid orderId, Guid productId,
        string serialNumber, RepairTicketItemStatus status, string problemDescription,
        string receivedCondition, RepairType? repairType, string? checkingResult,
        string? solutionDescription, long? totalAmount, DateTimeOffset? customerApprovedAt,
        Guid? customerApprovalRecordedBy, DateTimeOffset? repairFinishedAt,
        DateTimeOffset? deliveredToCustomerAt, DateTimeOffset updatedAt)
    {
        Id = id;
        RepairTicketId = repairTicketId;
        OrderId = orderId;
        ProductId = productId;
        SerialNumber = serialNumber;
        Status = status;
        ProblemDescription = problemDescription;
        ReceivedCondition = receivedCondition;
        RepairType = repairType;
        CheckingResult = checkingResult;
        SolutionDescription = solutionDescription;
        TotalAmount = totalAmount;
        CustomerApprovedAt = customerApprovedAt;
        CustomerApprovalRecordedBy = customerApprovalRecordedBy;
        RepairFinishedAt = repairFinishedAt;
        DeliveredToCustomerAt = deliveredToCustomerAt;
        UpdatedAt = updatedAt.ToUniversalTime();
    }

    internal static RepairTicketItem Create(Guid repairTicketId, RepairIntakeItemData data, DateTimeOffset now)
    {
        RepairTicketRules.EnsureValidItem(repairTicketId, data);
        return new RepairTicketItem(Guid.NewGuid(), repairTicketId, data, now);
    }

    internal static RepairTicketItem Restore(Guid id, Guid repairTicketId, Guid orderId,
        Guid productId, string serialNumber, RepairTicketItemStatus status,
        string problemDescription, string receivedCondition, RepairType? repairType,
        string? checkingResult, string? solutionDescription, long? totalAmount,
        DateTimeOffset? customerApprovedAt, Guid? customerApprovalRecordedBy,
        DateTimeOffset? repairFinishedAt, DateTimeOffset? deliveredToCustomerAt,
        DateTimeOffset updatedAt)
    {
        return new RepairTicketItem(id, repairTicketId, orderId, productId, serialNumber, status,
            problemDescription, receivedCondition, repairType, checkingResult, solutionDescription,
            totalAmount, customerApprovedAt, customerApprovalRecordedBy, repairFinishedAt,
            deliveredToCustomerAt, updatedAt);
    }

    internal RepairTicketItem WithReview(RepairItemReview review, DateTimeOffset now)
    {
        RepairTicketRules.EnsureCanReview(this, review);
        return new RepairTicketItem(Id, RepairTicketId, OrderId, ProductId, SerialNumber, Status,
            ProblemDescription, ReceivedCondition, review.RepairType,
            review.CheckingResult!.Trim(), review.SolutionDescription!.Trim(), review.TotalAmount,
            CustomerApprovedAt, CustomerApprovalRecordedBy, RepairFinishedAt,
            DeliveredToCustomerAt, now);
    }

    internal RepairTicketItem ApproveQuote(Guid actorId, DateTimeOffset now)
    {
        bool alreadyApproved = RepairTicketRules.EnsureCanApproveQuote(this, actorId);
        if (alreadyApproved)
        {
            return this;
        }

        DateTimeOffset approvedAt = now.ToUniversalTime();
        return new RepairTicketItem(Id, RepairTicketId, OrderId, ProductId, SerialNumber, Status,
            ProblemDescription, ReceivedCondition, RepairType, CheckingResult, SolutionDescription,
            TotalAmount, approvedAt, actorId, RepairFinishedAt, DeliveredToCustomerAt, approvedAt);
    }

    internal RepairTicketItem StartRepair(DateTimeOffset now)
    {
        bool alreadyStarted = RepairTicketRules.EnsureCanStartRepair(this);
        if (alreadyStarted)
        {
            return this;
        }

        return new RepairTicketItem(Id, RepairTicketId, OrderId, ProductId, SerialNumber,
            RepairTicketItemStatus.IN_PROGRESS, ProblemDescription, ReceivedCondition,
            RepairType, CheckingResult, SolutionDescription, TotalAmount, CustomerApprovedAt,
            CustomerApprovalRecordedBy, RepairFinishedAt, DeliveredToCustomerAt, now);
    }

    internal RepairTicketItem FinishRepair(string? solutionDescription, DateTimeOffset now)
    {
        bool alreadyFinished = RepairTicketRules.EnsureCanFinishRepair(this, solutionDescription);
        if (alreadyFinished)
        {
            return this;
        }

        DateTimeOffset finishedAt = now.ToUniversalTime();
        return new RepairTicketItem(Id, RepairTicketId, OrderId, ProductId, SerialNumber,
            RepairTicketItemStatus.READY_FOR_PICKUP, ProblemDescription, ReceivedCondition,
            RepairType, CheckingResult, solutionDescription!.Trim(), TotalAmount,
            CustomerApprovedAt, CustomerApprovalRecordedBy, finishedAt,
            DeliveredToCustomerAt, finishedAt);
    }

    internal RepairTicketItem Deliver(DateTimeOffset now)
    {
        bool alreadyDelivered = RepairTicketDeliveryRules.EnsureCanDeliverItem(this);
        if (alreadyDelivered)
        {
            return this;
        }

        DateTimeOffset deliveredAt = now.ToUniversalTime();
        return new RepairTicketItem(Id, RepairTicketId, OrderId, ProductId, SerialNumber,
            RepairTicketItemStatus.COMPLETED, ProblemDescription, ReceivedCondition,
            RepairType, CheckingResult, SolutionDescription, TotalAmount,
            CustomerApprovedAt, CustomerApprovalRecordedBy, RepairFinishedAt,
            deliveredAt, deliveredAt);
    }
}

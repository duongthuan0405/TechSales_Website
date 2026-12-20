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
    public string? CancellationReason { get; }
    public Guid? CancelledBy { get; }
    public DateTimeOffset? CancelledAt { get; }
    public DateTimeOffset UpdatedAt { get; }
    public Guid? ReviewedBy { get; private set; }
    public Guid? StartedBy { get; private set; }
    public Guid? FinishedBy { get; private set; }
    public Guid? DeliveredBy { get; private set; }
    public DateTimeOffset? ReviewedAt { get; private set; }
    public DateTimeOffset? StartedAt { get; private set; }

    private RepairTicketItem CopyActorsFrom(RepairTicketItem source)
    {
        ReviewedBy = source.ReviewedBy;
        StartedBy = source.StartedBy;
        FinishedBy = source.FinishedBy;
        DeliveredBy = source.DeliveredBy;
        ReviewedAt = source.ReviewedAt;
        StartedAt = source.StartedAt;
        return this;
    }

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
        DateTimeOffset? deliveredToCustomerAt, DateTimeOffset updatedAt,
        string? cancellationReason = null, Guid? cancelledBy = null,
        DateTimeOffset? cancelledAt = null)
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
        CancellationReason = cancellationReason;
        CancelledBy = cancelledBy;
        CancelledAt = cancelledAt?.ToUniversalTime();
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
        DateTimeOffset updatedAt, string? cancellationReason = null,
        Guid? cancelledBy = null, DateTimeOffset? cancelledAt = null,
        Guid? reviewedBy = null, Guid? startedBy = null, Guid? finishedBy = null,
        Guid? deliveredBy = null, DateTimeOffset? reviewedAt = null,
        DateTimeOffset? startedAt = null)
    {
        return new RepairTicketItem(id, repairTicketId, orderId, productId, serialNumber, status,
            problemDescription, receivedCondition, repairType, checkingResult, solutionDescription,
            totalAmount, customerApprovedAt, customerApprovalRecordedBy, repairFinishedAt,
            deliveredToCustomerAt, updatedAt, cancellationReason, cancelledBy, cancelledAt)
        {
            ReviewedBy = reviewedBy, StartedBy = startedBy, FinishedBy = finishedBy,
            DeliveredBy = deliveredBy, ReviewedAt = reviewedAt, StartedAt = startedAt
        };
    }

    internal RepairTicketItem WithReview(RepairItemReview review, DateTimeOffset now, Guid? actorId = null)
    {
        RepairTicketRules.EnsureCanReview(this, review);
        RepairTicketItem result = new RepairTicketItem(Id, RepairTicketId, OrderId, ProductId, SerialNumber, Status,
            ProblemDescription, ReceivedCondition, review.RepairType,
            review.CheckingResult!.Trim(), review.SolutionDescription!.Trim(), review.TotalAmount,
            CustomerApprovedAt, CustomerApprovalRecordedBy, RepairFinishedAt,
            DeliveredToCustomerAt, now, CancellationReason, CancelledBy, CancelledAt).CopyActorsFrom(this);
        result.ReviewedBy = actorId;
        result.ReviewedAt = now.ToUniversalTime();
        return result;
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
            TotalAmount, approvedAt, actorId, RepairFinishedAt, DeliveredToCustomerAt, approvedAt,
            CancellationReason, CancelledBy, CancelledAt).CopyActorsFrom(this);
    }

    internal RepairTicketItem StartRepair(DateTimeOffset now, Guid? actorId = null)
    {
        bool alreadyStarted = RepairTicketRules.EnsureCanStartRepair(this);
        if (alreadyStarted)
        {
            return this;
        }

        RepairTicketItem result = new RepairTicketItem(Id, RepairTicketId, OrderId, ProductId, SerialNumber,
            RepairTicketItemStatus.IN_PROGRESS, ProblemDescription, ReceivedCondition,
            RepairType, CheckingResult, SolutionDescription, TotalAmount, CustomerApprovedAt,
            CustomerApprovalRecordedBy, RepairFinishedAt, DeliveredToCustomerAt, now,
            CancellationReason, CancelledBy, CancelledAt).CopyActorsFrom(this);
        result.StartedBy = actorId;
        result.StartedAt = now.ToUniversalTime();
        return result;
    }

    internal RepairTicketItem FinishRepair(string? solutionDescription, DateTimeOffset now, Guid? actorId = null)
    {
        bool alreadyFinished = RepairTicketRules.EnsureCanFinishRepair(this, solutionDescription);
        if (alreadyFinished)
        {
            return this;
        }

        DateTimeOffset finishedAt = now.ToUniversalTime();
        RepairTicketItem result = new RepairTicketItem(Id, RepairTicketId, OrderId, ProductId, SerialNumber,
            RepairTicketItemStatus.READY_FOR_PICKUP, ProblemDescription, ReceivedCondition,
            RepairType, CheckingResult, solutionDescription!.Trim(), TotalAmount,
            CustomerApprovedAt, CustomerApprovalRecordedBy, finishedAt,
            DeliveredToCustomerAt, finishedAt, CancellationReason, CancelledBy, CancelledAt).CopyActorsFrom(this);
        result.FinishedBy = actorId;
        return result;
    }

    internal RepairTicketItem Deliver(DateTimeOffset now, Guid? actorId = null)
    {
        bool alreadyDelivered = RepairTicketDeliveryRules.EnsureCanDeliverItem(this);
        if (alreadyDelivered)
        {
            return this;
        }

        DateTimeOffset deliveredAt = now.ToUniversalTime();
        RepairTicketItem result = new RepairTicketItem(Id, RepairTicketId, OrderId, ProductId, SerialNumber,
            RepairTicketItemStatus.COMPLETED, ProblemDescription, ReceivedCondition,
            RepairType, CheckingResult, SolutionDescription, TotalAmount,
            CustomerApprovedAt, CustomerApprovalRecordedBy, RepairFinishedAt,
            deliveredAt, deliveredAt, CancellationReason, CancelledBy, CancelledAt).CopyActorsFrom(this);
        result.DeliveredBy = actorId;
        return result;
    }

    internal RepairTicketItem Cancel(string? cancellationReason, Guid cancelledBy,
        bool returnedToCustomer, DateTimeOffset now)
    {
        bool alreadyCancelled = RepairTicketCancellationRules.EnsureCanCancel(
            this, cancellationReason, cancelledBy);
        if (alreadyCancelled)
        {
            return this;
        }

        DateTimeOffset cancelledAt = now.ToUniversalTime();
        DateTimeOffset? deliveredAt = returnedToCustomer ? cancelledAt : null;
        RepairTicketItem result = new RepairTicketItem(Id, RepairTicketId, OrderId, ProductId, SerialNumber,
            RepairTicketItemStatus.CANCELLED, ProblemDescription, ReceivedCondition,
            RepairType, CheckingResult, SolutionDescription, 0, CustomerApprovedAt,
            CustomerApprovalRecordedBy, RepairFinishedAt, deliveredAt, cancelledAt,
            cancellationReason!.Trim(), cancelledBy, cancelledAt).CopyActorsFrom(this);
        if (returnedToCustomer) result.DeliveredBy = cancelledBy;
        return result;
    }

    internal RepairTicketItem DeliverCancelled(DateTimeOffset now, Guid? actorId = null)
    {
        RepairTicketDeliveryRules.EnsureCancelledItemCanBeDelivered(this);
        if (DeliveredToCustomerAt.HasValue)
        {
            return this;
        }

        DateTimeOffset deliveredAt = now.ToUniversalTime();
        RepairTicketItem result = new RepairTicketItem(Id, RepairTicketId, OrderId, ProductId, SerialNumber,
            RepairTicketItemStatus.CANCELLED, ProblemDescription, ReceivedCondition,
            RepairType, CheckingResult, SolutionDescription, TotalAmount,
            CustomerApprovedAt, CustomerApprovalRecordedBy, RepairFinishedAt,
            deliveredAt, deliveredAt, CancellationReason, CancelledBy, CancelledAt).CopyActorsFrom(this);
        result.DeliveredBy = actorId;
        return result;
    }
}

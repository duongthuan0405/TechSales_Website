namespace AfterSaleModule.Application.UseCases.GetRepairTicketById;

public sealed record GetRepairTicketById_UCOutput(
    Guid Id,
    Guid CustomerId,
    string ContactName,
    string ContactPhone,
    string? ContactNote,
    Guid CreatedBy,
    string? Note,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? CompletedAt,
    List<RepairTicketDetailItem> Items);

public sealed record RepairTicketDetailItem(
    Guid Id,
    Guid OrderId,
    Guid ProductId,
    string SerialNumber,
    string Status,
    string ProblemDescription,
    string ReceivedCondition,
    string? RepairType,
    string? CheckingResult,
    string? SolutionDescription,
    long? TotalAmount,
    DateTimeOffset? CustomerApprovedAt,
    Guid? CustomerApprovalRecordedBy,
    DateTimeOffset? RepairFinishedAt,
    DateTimeOffset? DeliveredToCustomerAt,
    string? CancellationReason,
    Guid? CancelledBy,
    DateTimeOffset? CancelledAt,
    DateTimeOffset UpdatedAt,
    Guid? ReviewedBy = null, Guid? StartedBy = null, Guid? FinishedBy = null,
    Guid? DeliveredBy = null, DateTimeOffset? ReviewedAt = null,
    DateTimeOffset? StartedAt = null);

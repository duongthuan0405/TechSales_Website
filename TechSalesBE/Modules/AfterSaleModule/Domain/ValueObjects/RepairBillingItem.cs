using AfterSaleModule.Domain.Enums;

namespace AfterSaleModule.Domain.ValueObjects;

internal sealed record RepairBillingItem(
    RepairTicketItemStatus Status,
    RepairType? RepairType,
    string? CheckingResult,
    string? SolutionDescription,
    long? TotalAmount,
    DateTimeOffset? CustomerApprovedAt,
    Guid? CustomerApprovalRecordedBy,
    DateTimeOffset? RepairFinishedAt,
    Guid ItemId = default);

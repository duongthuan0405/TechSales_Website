using AfterSaleModule.Domain.Enums;

namespace AfterSaleModule.Domain.ValueObjects;

internal sealed record RepairItemReview(RepairType RepairType, string? CheckingResult,
    string? SolutionDescription, long? TotalAmount);

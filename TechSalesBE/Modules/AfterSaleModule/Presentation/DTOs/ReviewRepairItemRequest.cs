namespace AfterSaleModule.Presentation.DTOs;

public sealed record ReviewRepairItemRequest(string? RepairType, string? CheckingResult,
    string? SolutionDescription, long? TotalAmount);

using System.Text.Json.Serialization;
namespace AfterSaleModule.Application.UseCases.ReviewRepairItem;

public sealed record ReviewRepairItem_UCOutput(Guid RepairTicketId, Guid RepairTicketItemId,
    Guid OrderId, Guid ProductId, string SerialNumber, string RepairType,
    string CheckingResult, string SolutionDescription, long TotalAmount,
    string ItemStatus, string TicketStatus, DateTimeOffset UpdatedAt, [property: JsonIgnore] bool Changed = false);

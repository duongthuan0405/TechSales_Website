using System.Text.Json.Serialization;
namespace AfterSaleModule.Application.UseCases.ApproveRepairQuote;

public sealed record ApproveRepairQuote_UCOutput(Guid RepairTicketId, Guid RepairTicketItemId,
    string RepairType, string CheckingResult, string SolutionDescription, long TotalAmount,
    DateTimeOffset CustomerApprovedAt, Guid CustomerApprovalRecordedBy,
    string ItemStatus, string TicketStatus, [property: JsonIgnore] bool Changed = false);

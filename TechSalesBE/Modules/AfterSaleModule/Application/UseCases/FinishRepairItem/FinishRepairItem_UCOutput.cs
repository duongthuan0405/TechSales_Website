using System.Text.Json.Serialization;
namespace AfterSaleModule.Application.UseCases.FinishRepairItem;

public sealed record FinishRepairItem_UCOutput(Guid RepairTicketId, Guid RepairTicketItemId,
    string SolutionDescription, string ItemStatus, string TicketStatus,
    DateTimeOffset RepairFinishedAt, DateTimeOffset UpdatedAt, [property: JsonIgnore] bool Changed = false);

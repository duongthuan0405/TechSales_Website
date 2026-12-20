using System.Text.Json.Serialization;
namespace AfterSaleModule.Application.UseCases.CancelRepairItem;

public sealed record CancelRepairItem_UCOutput(
    Guid RepairTicketId,
    Guid RepairTicketItemId,
    string CancellationReason,
    Guid CancelledBy,
    DateTimeOffset CancelledAt,
    DateTimeOffset? DeliveredToCustomerAt,
    long? TotalAmount,
    string ItemStatus,
    string TicketStatus,
    DateTimeOffset? CompletedAt,
    [property: JsonIgnore] bool Changed = false);

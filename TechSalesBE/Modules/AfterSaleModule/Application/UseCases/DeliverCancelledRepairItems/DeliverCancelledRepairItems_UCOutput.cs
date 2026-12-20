using System.Text.Json.Serialization;
namespace AfterSaleModule.Application.UseCases.DeliverCancelledRepairItems;

public sealed record DeliverCancelledRepairItems_UCOutput(
    Guid RepairTicketId,
    string TicketStatus,
    List<DeliverCancelledRepairItemOutput> DeliveredItems,
    List<DeliverCancelledRepairItemOutput> CancelledItemsStillAtShop,
    DateTimeOffset? CompletedAt,
    [property: JsonIgnore] bool Changed = false);

public sealed record DeliverCancelledRepairItemOutput(
    Guid RepairTicketItemId,
    string Status,
    DateTimeOffset? DeliveredToCustomerAt);

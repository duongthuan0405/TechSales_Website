using System.Text.Json.Serialization;
namespace AfterSaleModule.Application.UseCases.DeliverRepairItems;

public sealed record DeliverRepairItems_UCOutput(
    Guid RepairTicketId,
    string TicketStatus,
    List<DeliverRepairItemOutput> DeliveredItems,
    List<DeliverRepairItemOutput> ItemsStillAtShop,
    DateTimeOffset? CompletedAt,
    [property: JsonIgnore] bool Changed = false);

public sealed record DeliverRepairItemOutput(
    Guid RepairTicketItemId,
    string Status,
    DateTimeOffset? DeliveredToCustomerAt);

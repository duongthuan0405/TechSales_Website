namespace AfterSaleModule.Application.UseCases.DeliverRepairItems;

public sealed record DeliverRepairItems_UCOutput(
    Guid RepairTicketId,
    string TicketStatus,
    List<DeliverRepairItemOutput> DeliveredItems,
    List<DeliverRepairItemOutput> ItemsStillAtShop,
    DateTimeOffset? CompletedAt);

public sealed record DeliverRepairItemOutput(
    Guid RepairTicketItemId,
    string Status,
    DateTimeOffset? DeliveredToCustomerAt);

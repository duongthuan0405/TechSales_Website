namespace AfterSaleModule.Application.UseCases.DeliverCancelledRepairItems;

public sealed record DeliverCancelledRepairItems_UCOutput(
    Guid RepairTicketId,
    string TicketStatus,
    List<DeliverCancelledRepairItemOutput> DeliveredItems,
    List<DeliverCancelledRepairItemOutput> CancelledItemsStillAtShop,
    DateTimeOffset? CompletedAt);

public sealed record DeliverCancelledRepairItemOutput(
    Guid RepairTicketItemId,
    string Status,
    DateTimeOffset? DeliveredToCustomerAt);

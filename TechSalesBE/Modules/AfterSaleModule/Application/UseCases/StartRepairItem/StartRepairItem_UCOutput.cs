namespace AfterSaleModule.Application.UseCases.StartRepairItem;

public sealed record StartRepairItem_UCOutput(Guid RepairTicketId, Guid RepairTicketItemId,
    string ItemStatus, string TicketStatus, DateTimeOffset UpdatedAt);

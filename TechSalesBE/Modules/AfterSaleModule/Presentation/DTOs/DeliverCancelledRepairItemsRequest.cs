namespace AfterSaleModule.Presentation.DTOs;

public sealed record DeliverCancelledRepairItemsRequest(List<Guid>? RepairTicketItemIds);

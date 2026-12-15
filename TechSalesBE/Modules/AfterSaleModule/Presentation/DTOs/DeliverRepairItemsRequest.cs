namespace AfterSaleModule.Presentation.DTOs;

public sealed record DeliverRepairItemsRequest(List<Guid>? RepairTicketItemIds);

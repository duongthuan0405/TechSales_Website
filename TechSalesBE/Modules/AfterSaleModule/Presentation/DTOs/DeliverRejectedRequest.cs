namespace AfterSaleModule.Presentation.DTOs;

public sealed record DeliverRejectedRequest(List<Guid>? ItemIds);

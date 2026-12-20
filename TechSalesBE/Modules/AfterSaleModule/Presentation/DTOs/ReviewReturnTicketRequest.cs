namespace AfterSaleModule.Presentation.DTOs;

public sealed record ReviewReturnTicketRequest(List<ReviewReturnItemRequest>? Items);

public sealed record ReviewReturnItemRequest(Guid ItemId, string Decision, string? CheckingDescription, string? StockDisposition);

namespace AfterSaleModule.Presentation.DTOs;

public sealed record CreateReturnTicketRequest(string ReasonDescription, string ContactName,
    string ContactPhone, string? ContactNote, List<CreateReturnTicketItemRequest?>? Items);

public sealed record CreateReturnTicketItemRequest(Guid ProductId, string SerialNumber);

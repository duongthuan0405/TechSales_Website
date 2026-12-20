namespace AfterSaleModule.Presentation.DTOs;

public sealed record CreateRepairTicketRequest(string? ContactName, string? ContactPhone,
    string? ContactNote, string? Note, List<CreateRepairTicketItemRequest?>? Items);

public sealed record CreateRepairTicketItemRequest(Guid ProductId, string? SerialNumber,
    string? ProblemDescription, string? ReceivedCondition);

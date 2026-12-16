namespace AfterSaleModule.Application.UseCases.CreateRepairTicket;

public sealed record CreateRepairTicket_UCOutput(Guid Id, Guid CustomerId, Guid CreatedBy,
    string ContactName, string ContactPhone, string? ContactNote, string? Note, string Status,
    DateTimeOffset CreatedAt, List<CreatedRepairTicketItem> Items);

public sealed record CreatedRepairTicketItem(Guid Id, Guid OrderId, Guid ProductId,
    string SerialNumber, string Status, string ProblemDescription, string ReceivedCondition);

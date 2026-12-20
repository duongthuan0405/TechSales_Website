namespace AfterSaleModule.Application.UseCases.CreateReturnTicket;

public sealed record CreateReturnTicket_UCOutput(Guid Id, Guid OrderId, Guid CustomerId, Guid CreatedBy,
    string ReasonDescription, string ContactName, string ContactPhone, string? ContactNote, string Status,
    DateTimeOffset CreatedAt, List<CreatedReturnTicketItem> Items);

public sealed record CreatedReturnTicketItem(Guid Id, Guid ProductId, string SerialNumber,
    string Decision, long? RefundAmount, string? StockDisposition);

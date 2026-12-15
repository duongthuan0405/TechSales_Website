namespace AfterSaleModule.Application.UseCases.GetReturnTickets;

public sealed record GetReturnTickets_UCOutput(List<ReturnTicketListItem> Items, int TotalCount, int PageNumber, int PageSize);

public sealed record ReturnTicketListItem(Guid Id, Guid OrderId, Guid CustomerId, string ContactName,
    string ContactPhone, string Status, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt,
    int ItemCount, long? ApprovedRefundAmount);

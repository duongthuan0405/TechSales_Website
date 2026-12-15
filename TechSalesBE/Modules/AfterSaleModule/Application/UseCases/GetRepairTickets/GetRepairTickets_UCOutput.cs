namespace AfterSaleModule.Application.UseCases.GetRepairTickets;

public sealed record GetRepairTickets_UCOutput(
    List<RepairTicketListItem> Items,
    int TotalCount,
    int PageNumber,
    int PageSize);

public sealed record RepairTicketListItem(
    Guid Id,
    Guid CustomerId,
    string ContactName,
    string ContactPhone,
    string? ContactNote,
    string? Note,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? CompletedAt,
    int ItemCount,
    List<RepairTicketListDevice> Items);

public sealed record RepairTicketListDevice(
    Guid Id,
    Guid OrderId,
    Guid ProductId,
    string SerialNumber,
    string Status,
    long? TotalAmount);

using AfterSaleModule.Domain.Enums;

namespace AfterSaleModule.Domain.ValueObjects;

internal sealed record RepairTicketReadFilter(
    Guid? CustomerId,
    RepairTicketStatus? Status,
    RepairTicketItemStatus? ItemStatus,
    string? ContactPhone,
    string? SerialNumber,
    DateTimeOffset? From,
    DateTimeOffset? To,
    int PageNumber,
    int PageSize);

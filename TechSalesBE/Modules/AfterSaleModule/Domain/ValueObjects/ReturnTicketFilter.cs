using AfterSaleModule.Domain.Enums;

namespace AfterSaleModule.Domain.ValueObjects;

internal sealed record ReturnTicketFilter(Guid? CustomerId, ReturnTicketStatus? Status, Guid? OrderId,
    string? ContactPhone, DateTimeOffset? From, DateTimeOffset? To, int PageNumber, int PageSize);

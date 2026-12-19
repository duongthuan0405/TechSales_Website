namespace AfterSaleModule.Application.UseCases.LookupAfterSaleSerial;

public sealed record LookupAfterSaleSerial_UCOutput(List<AfterSaleSerialItem> Items);

public sealed record AfterSaleSerialItem(Guid ProductId, string SerialNumber, Guid? OrderId,
    Guid? CustomerId, string? OrderStatus, bool CanReturn, bool CanRepair, string? BlockingCode,
    string? BlockingReason, List<AfterSaleHoldingTicket> HoldingTickets, DateTimeOffset? OrderedAt = null);

public sealed record AfterSaleHoldingTicket(Guid TicketId, string TicketType);

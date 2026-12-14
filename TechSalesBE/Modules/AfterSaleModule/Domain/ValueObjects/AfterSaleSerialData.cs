using AfterSaleModule.Domain.Enums;

namespace AfterSaleModule.Domain.ValueObjects;

public sealed record AfterSaleSale(Guid OrderId, Guid CustomerId, Guid ProductId,
    string SerialNumber, string OrderStatus, DateTimeOffset OrderedAt);

public sealed record AfterSaleUnit(Guid ProductId, string SerialNumber, string Status);

internal sealed record AfterSaleCustody(Guid TicketId, string TicketType, Guid OrderId,
    Guid ProductId, string SerialNumber, bool IsHeld, bool WasReturned);

internal sealed record AfterSaleReturnRecord(Guid TicketId, Guid OrderId, Guid ProductId,
    string SerialNumber, ReturnItemDecision Decision, bool InventoryProcessed, bool ReturnedToCustomer);

internal sealed record AfterSaleRepairRecord(Guid TicketId, Guid OrderId, Guid ProductId,
    string SerialNumber, bool DeliveredToCustomer);

internal sealed record AfterSaleSerialAssessment(Guid ProductId, string SerialNumber,
    AfterSaleSale? Sale, bool CanReturn, bool CanRepair, string? BlockingCode,
    string? BlockingReason, bool IsAlreadyReturned, List<AfterSaleCustody> HoldingTickets);

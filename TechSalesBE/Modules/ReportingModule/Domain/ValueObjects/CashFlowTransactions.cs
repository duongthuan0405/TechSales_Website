namespace ReportingModule.Domain.ValueObjects;

public sealed record CashFlowTransactions(List<CashFlowPayment> Payments, List<CashFlowRefund> Refunds);

public sealed record CashFlowPayment(Guid Id, string? Type, Guid? SourceId, long Amount,
    DateTimeOffset? CompletedAt);

public sealed record CashFlowRefund(Guid Id, string? Type, Guid? OrderId, Guid? ReturnTicketId,
    long Amount, DateTimeOffset? CompletedAt);

namespace ReportingModule.Domain.ValueObjects;

public sealed record RefundStatisticsSourceData(List<RevenueOrder> Orders, List<RevenuePayment> Payments,
    List<CashFlowRefund> SuccessfulRefunds, List<NonSuccessfulRefund> NonSuccessfulRefunds);

public sealed record NonSuccessfulRefund(Guid Id, string? Type, Guid? OrderId, Guid? ReturnTicketId,
    string? Status, long Amount, DateTimeOffset CreatedAt);

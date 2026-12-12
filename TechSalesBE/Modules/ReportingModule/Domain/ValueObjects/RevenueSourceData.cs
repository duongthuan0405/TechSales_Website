namespace ReportingModule.Domain.ValueObjects;

public sealed record RevenueSourceData(List<RevenueOrder> Orders, List<RevenueRepair> Repairs,
    List<RevenuePayment> Payments, List<CashFlowRefund> Refunds);

public sealed record RevenueOrder(Guid Id, ReportOrderStatus Status, long TotalAmount, DateTimeOffset? DeliveredAt);

public sealed record RevenueRepair(Guid Id, List<RevenueRepairItem> Items);

public sealed record RevenueRepairItem(bool IsCompletedOrCancelled, long? FinalAmount,
    DateTimeOffset? DeliveredToCustomerAt);

public sealed record RevenuePayment(Guid Id, RevenuePaymentType Type, Guid SourceId, long Amount, DateTimeOffset? PaidAt);

public enum RevenuePaymentType
{
    ORDER,
    REPAIR
}

namespace ReportingModule.Domain.ValueObjects;

public sealed record StatisticsOrder(Guid Id, ReportOrderStatus Status, long TotalAmount, DateTimeOffset CreatedAt);

public sealed record SuccessfulOrderPayment(Guid OrderId, long Amount);

public enum ReportOrderStatus
{
    PENDING,
    APPROVED,
    SHIPPING,
    DELIVERED,
    CANCELLED
}

namespace OrderingModule.Contracts;

public interface IOrderReportingQuery
{
    Task<List<OrderReportingRow>> GetCreatedInPeriodAsync(DateTimeOffset fromInclusive, DateTimeOffset toExclusive,
        CancellationToken cancellationToken);

    Task<List<OrderReportingRow>> GetByIdsAsync(List<Guid> orderIds, CancellationToken cancellationToken);

    Task<List<OrderReportingRow>> GetDeliveredCreatedBeforeAsync(DateTimeOffset toExclusive,
        CancellationToken cancellationToken);

    Task<List<OrderReportingGoods>> GetGoodsByOrderIdsAsync(List<Guid> orderIds, CancellationToken cancellationToken);
}

public sealed record OrderReportingRow(Guid Id, string Status, long TotalAmount, DateTimeOffset CreatedAt,
    DateTimeOffset? DeliveredAt = null);

public sealed record OrderReportingGoods(Guid OrderId, long OrderDiscountAmount, List<OrderReportingLine> Lines);

public sealed record OrderReportingLine(Guid ProductId, long UnitPrice, int Quantity);

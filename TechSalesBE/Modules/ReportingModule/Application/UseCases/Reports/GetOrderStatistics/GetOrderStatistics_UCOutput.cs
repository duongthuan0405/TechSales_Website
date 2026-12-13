using ReportingModule.Domain.Rules;

namespace ReportingModule.Application.UseCases.Reports.GetOrderStatistics;

internal sealed record GetOrderStatistics_UCOutput(int TotalOrders, List<OrderStatusCount> OrdersByStatus,
    long PendingOrderValue, int DeliveredAndPaidOrderCount);

using AfterSaleModule.Contracts;
using OrderingModule.Contracts;
using PaymentRefundModule.Contracts;
using ReportingModule.Application.Ports;
using ReportingModule.Domain.ValueObjects;

namespace TechSalesBE.WebAPI.Integration;

internal sealed class ReportingStaffWorkAdapter : IStaffWorkSource
{
    private readonly IOrderWorkCounts _orders;
    private readonly IAfterSaleWorkCounts _afterSale;
    private readonly IPaymentRefundWorkCounts _payments;

    public ReportingStaffWorkAdapter(IOrderWorkCounts orders, IAfterSaleWorkCounts afterSale,
        IPaymentRefundWorkCounts payments)
    {
        _orders = orders;
        _afterSale = afterSale;
        _payments = payments;
    }

    public async Task<StaffWorkCounts> ReadAsync(CancellationToken cancellationToken)
    {
        // Each provider owns a different DbContext. Each provider serializes its own queries.
        Task<OrderWorkCounts> ordersTask = _orders.GetAsync(cancellationToken);
        Task<AfterSaleWorkCounts> afterSaleTask = _afterSale.GetAsync(cancellationToken);
        Task<PaymentRefundWorkCounts> paymentsTask = _payments.GetAsync(cancellationToken);
        await Task.WhenAll(ordersTask, afterSaleTask, paymentsTask);
        OrderWorkCounts orders = await ordersTask;
        AfterSaleWorkCounts afterSale = await afterSaleTask;
        PaymentRefundWorkCounts payments = await paymentsTask;

        return new StaffWorkCounts(orders.Pending, orders.Approved, orders.Shipping,
            afterSale.ReturnChecking, afterSale.ReturnProcessing, afterSale.RepairChecking,
            afterSale.RepairInProgress, afterSale.RepairReadyForPickup,
            payments.PendingPayments, payments.PendingRefunds);
    }
}

using OrderingModule.Application.Ports;
using PaymentRefundModule.Contracts;

namespace TechSalesBE.WebAPI.Integration;

internal sealed class OrderingCancellationPaymentsAdapter : IOrderingCancellationPayments
{
    private readonly IOrderCancellationPayments _payments;
    public OrderingCancellationPaymentsAdapter(IOrderCancellationPayments payments)
    {
        _payments = payments;
    }
    public Task ReconcileAsync(Guid orderId, CancellationToken cancellationToken)
    {
        return _payments.ReconcileAsync(orderId, cancellationToken);
    }
}

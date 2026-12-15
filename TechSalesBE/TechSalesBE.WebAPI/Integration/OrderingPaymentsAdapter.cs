using OrderingModule.Application.Ports;
using PaymentRefundModule.Contracts;
namespace TechSalesBE.WebAPI.Integration;
internal sealed class OrderingPaymentsAdapter : IOrderingPayments
{
    private readonly IOrderPaymentStatus _payments;
    public OrderingPaymentsAdapter(IOrderPaymentStatus payments)
    {
        _payments = payments;
    }
    public async Task<OrderingPaymentSnapshot?> GetLatestOrderPaymentAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var row = await _payments.GetAsync(orderId, cancellationToken);
        if (row == null)
        {
            return null;
        }
        return new OrderingPaymentSnapshot(row.Status, row.MethodType, row.MethodCode);
    }
}

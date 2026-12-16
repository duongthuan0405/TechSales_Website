using OrderingModule.Contracts;
using PaymentRefundModule.Application.Ports;

namespace TechSalesBE.WebAPI.Integration;

internal sealed class CancelledOrderQueryAdapter : ICancelledOrderQuery
{
    private readonly IOrderCancellationQuery _orders;
    public CancelledOrderQueryAdapter(IOrderCancellationQuery orders)
    {
        _orders = orders;
    }
    public Task<bool> IsCancelledAsync(Guid orderId, CancellationToken cancellationToken = default)
    {
        return _orders.IsCancelledAsync(orderId, cancellationToken);
    }
}

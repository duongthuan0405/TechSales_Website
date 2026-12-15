using PaymentRefundModule.Application.Ports;
using OrderingModule.Contracts;
namespace TechSalesBE.WebAPI.Integration;
internal sealed class OrderOwnershipAdapter : IOrderOwnershipPort
{
    private readonly IOrderPaymentQuery _orders;
    public OrderOwnershipAdapter(IOrderPaymentQuery orders)
    {
        _orders = orders;
    }
    public async Task<bool> IsOwnedByCustomerAsync(Guid orderId, Guid customerId, CancellationToken cancellationToken = default)
    {
        return (await _orders.CheckAsync(orderId, customerId, cancellationToken)).Status == OrderPaymentQueryStatus.Found;
    }
}

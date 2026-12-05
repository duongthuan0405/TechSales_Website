using OrderingModule.Application.Ports;

namespace TechSalesBE.WebAPI.Integration;

internal sealed class OrderingShippingAdapter : IOrderingShipping
{
    private readonly OrderingCheckoutMockData _data;

    public OrderingShippingAdapter(OrderingCheckoutMockData data)
    {
        _data = data;
    }

    public Task<OrderingShippingQuote?> GetQuoteAsync(Guid customerId, Guid addressId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // TODO: Ghép contract Shipping; trả snapshot cùng OwnerId để Domain kiểm tra ownership.
        lock (_data.SyncRoot)
        {
            _data.Addresses.TryGetValue(addressId, out OrderingShippingQuote? quote);
            return Task.FromResult(quote);
        }
    }
}

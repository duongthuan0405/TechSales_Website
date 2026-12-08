using OrderingModule.Application.Ports;
using ShippingModule.Contracts;
namespace TechSalesBE.WebAPI.Integration;
internal sealed class OrderingShippingAdapter : IOrderingShipping
{
    private readonly IShippingCheckout _shipping;
    public OrderingShippingAdapter(IShippingCheckout shipping)
    {
        _shipping = shipping;
    }
    public async Task<OrderingShippingQuote?> GetQuoteAsync(Guid customerId, Guid addressId, CancellationToken cancellationToken)
    {
        var row = await _shipping.GetAsync(customerId, addressId, cancellationToken);
        if (row == null)
        {
            return null;
        }
        return new OrderingShippingQuote(row.AddressId, row.CustomerId, row.Address, row.Fee);
    }
}

using AfterSaleModule.Application.Ports;
using AfterSaleModule.Domain.ValueObjects;
using OrderingModule.Contracts;

namespace TechSalesBE.WebAPI.Integration;

internal sealed class ReturnOrderPricingAdapter : IReturnOrderPricing
{
    private readonly IOrderReturnPricing _orders;

    public ReturnOrderPricingAdapter(IOrderReturnPricing orders)
    {
        _orders = orders;
    }

    public async Task<ReturnOrderPricing?> GetAsync(Guid orderId, CancellationToken cancellationToken)
    {
        OrderReturnPricingSnapshot? pricing = await _orders.GetAsync(orderId, cancellationToken);
        if (pricing == null)
        {
            return null;
        }
        return new ReturnOrderPricing(pricing.OrderId, pricing.CustomerId, pricing.Status,
            pricing.TotalProductAmount, pricing.ShippingFee, pricing.DiscountAmount, pricing.TotalAmount,
            pricing.ProductDiscountAmount, pricing.Lines.Select(line => new ReturnOrderLinePricing(
                line.ProductId, line.UnitPrice, line.Quantity, line.DeliveredSerials)).ToList());
    }
}

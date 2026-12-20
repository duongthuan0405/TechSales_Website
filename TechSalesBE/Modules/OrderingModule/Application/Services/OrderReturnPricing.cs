using MediatR;
using OrderingModule.Application.UseCases.Orders.GetReturnPricing;
using OrderingModule.Contracts;

namespace OrderingModule.Application.Services;

internal sealed class OrderReturnPricing : IOrderReturnPricing
{
    private readonly ISender _sender;

    public OrderReturnPricing(ISender sender)
    {
        _sender = sender;
    }

    public async Task<OrderReturnPricingSnapshot?> GetAsync(Guid orderId, CancellationToken cancellationToken = default)
    {
        GetReturnPricing_UCOutput output = await _sender.Send(new GetReturnPricing_UCInput(orderId), cancellationToken);
        Domain.ValueObjects.OrderReturnPricing? pricing = output.Pricing;
        if (pricing == null)
        {
            return null;
        }
        return new OrderReturnPricingSnapshot(pricing.OrderId, pricing.CustomerId, pricing.Status,
            pricing.TotalProductAmount, pricing.ShippingFee, pricing.DiscountAmount, pricing.TotalAmount,
            pricing.ProductDiscountAmount, pricing.Lines.Select(line => new OrderReturnLineSnapshot(
                line.ProductId, line.UnitPrice, line.Quantity, line.DeliveredSerials)).ToList());
    }
}

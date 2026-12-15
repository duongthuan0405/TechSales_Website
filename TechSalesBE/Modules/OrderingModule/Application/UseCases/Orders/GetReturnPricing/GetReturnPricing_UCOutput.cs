using OrderingModule.Domain.ValueObjects;

namespace OrderingModule.Application.UseCases.Orders.GetReturnPricing;

internal sealed record GetReturnPricing_UCOutput(OrderReturnPricing? Pricing);

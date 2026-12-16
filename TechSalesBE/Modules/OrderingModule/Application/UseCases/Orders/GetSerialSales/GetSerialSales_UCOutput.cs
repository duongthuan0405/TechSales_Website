using OrderingModule.Domain.ValueObjects;

namespace OrderingModule.Application.UseCases.Orders.GetSerialSales;

internal sealed record GetSerialSales_UCOutput(List<OrderSerialSale> Items);

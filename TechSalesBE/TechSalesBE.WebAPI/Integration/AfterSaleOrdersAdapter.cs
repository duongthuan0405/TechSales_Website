using AfterSaleModule.Application.Ports;
using AfterSaleModule.Domain.ValueObjects;
using OrderingModule.Contracts;

namespace TechSalesBE.WebAPI.Integration;

internal sealed class AfterSaleOrdersAdapter : IAfterSaleOrders
{
    private readonly IOrderSerialSales _orders;

    public AfterSaleOrdersAdapter(IOrderSerialSales orders)
    {
        _orders = orders;
    }

    public async Task<List<AfterSaleSale>> GetSerialSalesAsync(string serialNumber, Guid? productId, CancellationToken cancellationToken)
    {
        List<OrderSerialSaleSnapshot> sales = await _orders.GetAsync(serialNumber, productId, cancellationToken);
        return sales.Select(item => new AfterSaleSale(item.OrderId, item.CustomerId, item.ProductId,
            item.SerialNumber, item.OrderStatus, item.OrderedAt)).ToList();
    }
}

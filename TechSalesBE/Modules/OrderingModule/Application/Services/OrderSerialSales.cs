using MediatR;
using OrderingModule.Application.UseCases.Orders.GetSerialSales;
using OrderingModule.Contracts;

namespace OrderingModule.Application.Services;

internal sealed class OrderSerialSales : IOrderSerialSales
{
    private readonly ISender _sender;

    public OrderSerialSales(ISender sender)
    {
        _sender = sender;
    }

    public async Task<List<OrderSerialSaleSnapshot>> GetAsync(string serialNumber, Guid? productId,
        CancellationToken cancellationToken = default)
    {
        GetSerialSales_UCOutput output = await _sender.Send(new GetSerialSales_UCInput(serialNumber, productId), cancellationToken);
        return output.Items.Select(item => new OrderSerialSaleSnapshot(item.OrderId, item.CustomerId,
            item.ProductId, item.SerialNumber, item.Status.ToString(), item.OrderedAt)).ToList();
    }
}

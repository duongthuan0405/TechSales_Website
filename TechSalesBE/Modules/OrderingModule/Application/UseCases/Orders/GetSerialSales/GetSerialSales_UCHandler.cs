using MediatR;
using OrderingModule.Application.Repositories;
using OrderingModule.Domain.ValueObjects;

namespace OrderingModule.Application.UseCases.Orders.GetSerialSales;

internal sealed class GetSerialSales_UCHandler : IRequestHandler<GetSerialSales_UCInput, GetSerialSales_UCOutput>
{
    private readonly IOrderSerialSaleReader _reader;

    public GetSerialSales_UCHandler(IOrderSerialSaleReader reader)
    {
        _reader = reader;
    }

    public async Task<GetSerialSales_UCOutput> Handle(GetSerialSales_UCInput input, CancellationToken cancellationToken)
    {
        List<OrderSerialSale> items = await _reader.GetAsync(input.SerialNumber.Trim(), input.ProductId, cancellationToken);
        return new GetSerialSales_UCOutput(items);
    }
}

using InventoryModule.Application.Repositories;
using InventoryModule.Domain.Entities;
using MediatR;

namespace InventoryModule.Application.UseCases.GetSerialUnits;

internal sealed class GetSerialUnits_UCHandler : IRequestHandler<GetSerialUnits_UCInput, GetSerialUnits_UCOutput>
{
    private readonly IProductUnitReader _reader;

    public GetSerialUnits_UCHandler(IProductUnitReader reader)
    {
        _reader = reader;
    }

    public async Task<GetSerialUnits_UCOutput> Handle(GetSerialUnits_UCInput input, CancellationToken cancellationToken)
    {
        List<ProductUnit> items = await _reader.GetBySerialAsync(input.SerialNumber.Trim(), input.ProductId, cancellationToken);
        return new GetSerialUnits_UCOutput(items);
    }
}

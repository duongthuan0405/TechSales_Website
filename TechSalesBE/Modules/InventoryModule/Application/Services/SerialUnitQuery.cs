using InventoryModule.Application.UseCases.GetSerialUnits;
using InventoryModule.Contracts;
using MediatR;

namespace InventoryModule.Application.Services;

internal sealed class SerialUnitQuery : ISerialUnitQuery
{
    private readonly ISender _sender;

    public SerialUnitQuery(ISender sender)
    {
        _sender = sender;
    }

    public async Task<List<SerialUnitSnapshot>> GetAsync(string serialNumber, Guid? productId,
        CancellationToken cancellationToken = default)
    {
        GetSerialUnits_UCOutput output = await _sender.Send(new GetSerialUnits_UCInput(serialNumber, productId), cancellationToken);
        return output.Items.Select(item => new SerialUnitSnapshot(item.ProductId, item.SerialNumber, item.Status.ToString())).ToList();
    }
}

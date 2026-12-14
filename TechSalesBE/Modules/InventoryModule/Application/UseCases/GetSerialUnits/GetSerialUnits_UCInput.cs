using MediatR;

namespace InventoryModule.Application.UseCases.GetSerialUnits;

internal sealed record GetSerialUnits_UCInput(string SerialNumber, Guid? ProductId) : IRequest<GetSerialUnits_UCOutput>;

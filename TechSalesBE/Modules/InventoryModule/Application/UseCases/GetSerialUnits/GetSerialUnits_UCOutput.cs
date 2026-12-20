using InventoryModule.Domain.Entities;

namespace InventoryModule.Application.UseCases.GetSerialUnits;

internal sealed record GetSerialUnits_UCOutput(List<ProductUnit> Items);

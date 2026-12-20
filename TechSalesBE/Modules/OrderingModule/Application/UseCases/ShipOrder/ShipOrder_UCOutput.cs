using System.Text.Json.Serialization;
namespace OrderingModule.Application.UseCases.ShipOrder;

internal sealed record ShipOrder_UCOutput(Guid OrderId, string Status, [property: JsonIgnore] bool Changed = false);

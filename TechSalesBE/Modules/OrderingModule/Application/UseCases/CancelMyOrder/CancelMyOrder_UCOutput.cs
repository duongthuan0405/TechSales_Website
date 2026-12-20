using System.Text.Json.Serialization;
namespace OrderingModule.Application.UseCases.CancelMyOrder;

internal sealed record CancelMyOrder_UCOutput(Guid OrderId, string Status, [property: JsonIgnore] bool Changed = false);

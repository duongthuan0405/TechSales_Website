using System.Text.Json.Serialization;
namespace OrderingModule.Application.UseCases.DeliverOrder;

internal sealed record DeliverOrder_UCOutput(Guid OrderId, string Status, [property: JsonIgnore] bool Changed = false);

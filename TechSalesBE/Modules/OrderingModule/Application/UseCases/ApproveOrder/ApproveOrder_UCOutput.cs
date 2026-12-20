using System.Text.Json.Serialization;
namespace OrderingModule.Application.UseCases.ApproveOrder;

internal sealed record ApproveOrder_UCOutput(Guid OrderId, string Status, [property: JsonIgnore] bool Changed = false);

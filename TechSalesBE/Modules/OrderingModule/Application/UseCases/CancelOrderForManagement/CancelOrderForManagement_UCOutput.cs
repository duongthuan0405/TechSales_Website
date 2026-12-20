using System.Text.Json.Serialization;
namespace OrderingModule.Application.UseCases.CancelOrderForManagement;

internal sealed record CancelOrderForManagement_UCOutput(Guid OrderId, string Status, [property: JsonIgnore] bool Changed = false);

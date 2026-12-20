using System.Text.Json.Serialization;
namespace AfterSaleModule.Application.UseCases.ProcessReturnInventory;
public sealed record ProcessReturnInventory_UCOutput(Guid Id, List<ReturnInventoryItemResult> Items, [property: JsonIgnore] bool Changed = false);
public sealed record ReturnInventoryItemResult(Guid ItemId, DateTimeOffset? InventoryProcessedAt, string? ErrorCode, string? ErrorMessage,
    [property: JsonIgnore] bool Changed = false);

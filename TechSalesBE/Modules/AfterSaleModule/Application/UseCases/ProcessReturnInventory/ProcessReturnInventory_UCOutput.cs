namespace AfterSaleModule.Application.UseCases.ProcessReturnInventory;
public sealed record ProcessReturnInventory_UCOutput(Guid Id, List<ReturnInventoryItemResult> Items);
public sealed record ReturnInventoryItemResult(Guid ItemId, DateTimeOffset? InventoryProcessedAt, string? ErrorCode, string? ErrorMessage);

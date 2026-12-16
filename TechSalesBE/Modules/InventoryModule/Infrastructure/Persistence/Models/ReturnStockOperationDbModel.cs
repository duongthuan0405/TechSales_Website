namespace InventoryModule.Infrastructure.Persistence.Models;
internal sealed class ReturnStockOperationDbModel
{
    public Guid OperationId { get; set; }
    public Guid ProductId { get; set; }
    public string SerialNumber { get; set; } = string.Empty;
    public string TargetStatus { get; set; } = string.Empty;
    public DateTimeOffset ProcessedAt { get; set; }
}

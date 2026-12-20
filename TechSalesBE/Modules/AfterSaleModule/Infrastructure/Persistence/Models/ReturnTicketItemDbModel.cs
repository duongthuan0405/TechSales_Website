using AfterSaleModule.Domain.Enums;

namespace AfterSaleModule.Infrastructure.Persistence.Models;

internal sealed class ReturnTicketItemDbModel
{
    public Guid Id { get; set; }
    public Guid ReturnTicketId { get; set; }
    public Guid ProductId { get; set; }
    public string SerialNumber { get; set; } = string.Empty;
    public ReturnItemDecision Decision { get; set; } = ReturnItemDecision.PENDING;
    public string? CheckingDescription { get; set; }
    public long? RefundAmount { get; set; }
    public ReturnStockDisposition? StockDisposition { get; set; }
    public DateTimeOffset? InventoryProcessedAt { get; set; }
    public DateTimeOffset? ReturnedToCustomerAt { get; set; }
    public Guid? InventoryProcessedBy { get; set; }
    public Guid? ReturnedToCustomerBy { get; set; }

    public ReturnTicketDbModel ReturnTicket { get; set; } = null!;
}

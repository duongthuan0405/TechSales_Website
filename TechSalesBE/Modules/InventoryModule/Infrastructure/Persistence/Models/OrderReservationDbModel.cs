namespace InventoryModule.Infrastructure.Persistence.Models;

internal sealed class OrderReservationDbModel
{
    public Guid OrderId { get; set; }
    public Guid ProductId { get; set; }
    public int Quantity { get; set; }
    public string State { get; set; } = "RESERVED";
    public string SerialsJson { get; set; } = "[]";
}

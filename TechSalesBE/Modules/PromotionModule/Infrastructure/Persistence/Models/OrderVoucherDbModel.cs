namespace PromotionModule.Infrastructure.Persistence.Models;

internal sealed class OrderVoucherDbModel
{
    public Guid CustomerId { get; set; }
    public long ProductAmount { get; set; }
    public long DiscountAmount { get; set; }
    public bool Restored { get; set; }
    public Guid OrderId { get; set; }
    public Guid VoucherId { get; set; }
}

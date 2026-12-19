using OrderingModule.Domain.Enums;
using OrderingModule.Domain.Rules;

namespace OrderingModule.Domain.Entities;

internal sealed class Order
{
    public Guid Id { get; }
    public Guid UserId { get; }
    public OrderStatus Status { get; private set; }
    public long TotalProductAmount { get; }
    public long ShippingFee { get; }
    public long DiscountAmount { get; }
    public long? ProductDiscountAmount { get; }
    public long TotalAmount { get; }
    public string ShippingAddressSnapshot { get; }
    public DateTimeOffset CreatedAt { get; }
    public DateTimeOffset? UpdatedAt { get; private set; }
    public DateTimeOffset? DeliveredAt { get; private set; }
    public List<OrderItem> Items { get; }

    public Order(Guid id, Guid userId, OrderStatus status, long totalProductAmount, long shippingFee,
        long discountAmount, long totalAmount, string shippingAddressSnapshot, DateTimeOffset createdAt,
        DateTimeOffset? updatedAt, List<OrderItem> items, long? productDiscountAmount = null,
        DateTimeOffset? deliveredAt = null)
    {
        OrderRules.EnsureValidId(id);
        OrderRules.EnsureValidId(userId);
        OrderRules.EnsureSnapshot(shippingAddressSnapshot);
        OrderRules.EnsureItemsBelongToOrder(id, items);
        OrderRules.EnsureTotals(totalProductAmount, shippingFee, discountAmount, totalAmount);
        OrderRules.EnsureProductDiscount(totalProductAmount, shippingFee, discountAmount, productDiscountAmount);
        Id = id;
        UserId = userId;
        Status = status;
        TotalProductAmount = totalProductAmount;
        ShippingFee = shippingFee;
        DiscountAmount = discountAmount;
        ProductDiscountAmount = productDiscountAmount;
        TotalAmount = totalAmount;
        ShippingAddressSnapshot = shippingAddressSnapshot;
        CreatedAt = createdAt;
        UpdatedAt = updatedAt;
        DeliveredAt = deliveredAt;
        Items = new List<OrderItem>(items);
    }

    public static Order Create(Guid id, Guid userId, List<OrderItem> items, long shippingFee,
        long discountAmount, string shippingAddressSnapshot, DateTimeOffset createdAt, long? productDiscountAmount = null)
    {
        OrderRules.EnsureNonEmptyItems(items);
        long productAmount = OrderRules.GetProductAmount(items);
        long totalAmount = OrderRules.GetTotalAmount(productAmount, shippingFee, discountAmount);
        return new Order(id, userId, OrderStatus.PENDING, productAmount, shippingFee, discountAmount,
            totalAmount, shippingAddressSnapshot, createdAt, null, items, productDiscountAmount);
    }

    public void TransitionTo(OrderStatus targetStatus, DateTimeOffset updatedAt)
    {
        OrderLifecycleRules.EnsureCanTransition(Status, targetStatus);
        Status = targetStatus;
        UpdatedAt = updatedAt;
        if (targetStatus == OrderStatus.DELIVERED)
        {
            DeliveredAt = updatedAt;
        }
    }
}

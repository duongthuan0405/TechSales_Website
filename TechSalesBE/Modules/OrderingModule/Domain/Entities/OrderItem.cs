using OrderingModule.Domain.Rules;

namespace OrderingModule.Domain.Entities;

internal sealed class OrderItem
{
    public Guid OrderId { get; }
    public Guid ProductId { get; }
    public long Price { get; }
    public int Quantity { get; }
    public List<string> SerialNumbers { get; }

    public OrderItem(Guid orderId, Guid productId, long price, int quantity, List<string>? serialNumbers = null)
    {
        OrderRules.EnsureValidId(orderId);
        OrderRules.EnsureValidId(productId);
        OrderRules.EnsureItemAmounts(price, quantity);
        OrderId = orderId;
        ProductId = productId;
        Price = price;
        Quantity = quantity;
        SerialNumbers = serialNumbers == null ? new List<string>() : new List<string>(serialNumbers);
    }
}

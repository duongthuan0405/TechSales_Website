using OrderingModule.Domain.Enums;
using OrderingModule.Domain.Rules;

namespace OrderingModule.Domain.Entities;

internal sealed class OrderItemUnit
{
    public Guid OrderId { get; }
    public Guid ProductId { get; }
    public string SerialNumber { get; }
    public OrderItemStatus? Status { get; }

    public OrderItemUnit(
        Guid orderId,
        Guid productId,
        string? serialNumber,
        OrderItemStatus? status)
    {
        OrderItemUnitRules.EnsureValidIdentity(orderId, productId, serialNumber);
        OrderItemUnitRules.EnsureValidStatus(status);

        OrderId = orderId;
        ProductId = productId;
        SerialNumber = serialNumber!;
        Status = status;
    }

    public static OrderItemUnit Create(
        Guid orderId,
        Guid productId,
        string? serialNumber,
        OrderItemStatus? status)
    {
        return new OrderItemUnit(orderId, productId, serialNumber, status);
    }
}

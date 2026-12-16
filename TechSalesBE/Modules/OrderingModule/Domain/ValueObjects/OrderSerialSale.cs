using OrderingModule.Domain.Enums;

namespace OrderingModule.Domain.ValueObjects;

internal sealed record OrderSerialSale(Guid OrderId, Guid CustomerId, Guid ProductId,
    string SerialNumber, OrderStatus Status, DateTimeOffset OrderedAt);

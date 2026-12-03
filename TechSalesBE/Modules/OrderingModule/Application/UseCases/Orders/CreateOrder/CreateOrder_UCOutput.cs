namespace OrderingModule.Application.UseCases.Orders.CreateOrder;

internal sealed record CreateOrder_UCOutput(Guid OrderId, string Status, List<CreateOrderItemOutput> Items,
    string ShippingAddressSnapshot, long TotalProductAmount, long ShippingFee, long DiscountAmount,
    long TotalAmount, DateTimeOffset CreatedAt, bool CartUpdated, string? Warning);

internal sealed record CreateOrderItemOutput(Guid ProductId, long Price, int Quantity);

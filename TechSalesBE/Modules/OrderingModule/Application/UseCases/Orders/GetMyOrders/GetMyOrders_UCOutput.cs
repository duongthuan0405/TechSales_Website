namespace OrderingModule.Application.UseCases.Orders.GetMyOrders;

internal sealed record GetMyOrders_UCOutput(List<GetMyOrders_Order> Items, int TotalCount, int PageNumber, int PageSize);

internal sealed record GetMyOrders_Order(
    Guid Id, string Status, long TotalProductAmount, long ShippingFee, long DiscountAmount,
    long TotalAmount, DateTimeOffset CreatedAt, DateTimeOffset? UpdatedAt, List<GetMyOrders_Item> Items);

internal sealed record GetMyOrders_Item(Guid ProductId, long Price, int Quantity);

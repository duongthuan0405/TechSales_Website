namespace OrderingModule.Application.UseCases.Orders.GetOrdersForManagement;

internal sealed record GetOrdersForManagement_UCOutput(
    List<GetOrdersForManagement_Order> Items, int TotalCount, int PageNumber, int PageSize);

internal sealed record GetOrdersForManagement_Order(
    Guid Id, Guid UserId, string Status, long TotalProductAmount, long ShippingFee, long DiscountAmount,
    long TotalAmount, DateTimeOffset CreatedAt, DateTimeOffset? UpdatedAt, List<GetOrdersForManagement_Item> Items);

internal sealed record GetOrdersForManagement_Item(Guid ProductId, long Price, int Quantity);

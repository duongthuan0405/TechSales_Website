namespace OrderingModule.Application.UseCases.Orders.GetOrderByIdForManagement;

internal sealed record GetOrderByIdForManagement_UCOutput(
    Guid Id, Guid UserId, string Status, long TotalProductAmount, long ShippingFee, long DiscountAmount,
    long TotalAmount, string ShippingAddressSnapshot, DateTimeOffset CreatedAt, DateTimeOffset? UpdatedAt,
    List<GetOrderByIdForManagement_Item> Items);

internal sealed record GetOrderByIdForManagement_Item(
    Guid ProductId, long Price, int Quantity, List<string> SerialNumbers);

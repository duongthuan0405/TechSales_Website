namespace OrderingModule.Domain.Exceptions;

internal static class DomainExceptionMessage
{
    public const string InvalidOrderItemUnit = "Thông tin serial của sản phẩm không hợp lệ.";
    public const string InvalidOrderItemUnitStatus = "Trạng thái OrderItemUnit không hợp lệ.";
    public const string OrderItemUnitProductMismatch = "Serial không thuộc sản phẩm của OrderItem.";
    public const string OrderItemUnitCountMismatch = "Số lượng serial không khớp với số lượng sản phẩm trong đơn hàng.";
    public const string DuplicateOrderItemUnitSerial = "Danh sách serial chứa cặp sản phẩm và serial bị trùng.";
    public const string InvalidOrderStatusTransition = "Trạng thái đơn hàng không cho phép thực hiện chuyển đổi này.";
}

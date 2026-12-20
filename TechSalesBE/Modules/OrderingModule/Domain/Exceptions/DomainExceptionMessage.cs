namespace OrderingModule.Domain.Exceptions;

internal static partial class DomainExceptionMessage
{
    public const string CustomerCancellationNotAllowed = "Chỉ được tự hủy đơn đang chờ duyệt. Vui lòng liên hệ cửa hàng nếu đơn đã được xử lý.";
    public const string ApprovedSerialsCannotChange = "Không được thay đổi serial của đơn đã duyệt.";
    // OrderItemUnit và Order Lifecycle
    public const string InvalidOrderItemUnit = "Thông tin serial của sản phẩm không hợp lệ.";
    public const string InvalidOrderItemUnitStatus = "Trạng thái OrderItemUnit không hợp lệ.";
    public const string OrderItemUnitProductMismatch = "Serial không thuộc sản phẩm của OrderItem.";
    public const string OrderItemUnitCountMismatch = "Số lượng serial không khớp với số lượng sản phẩm trong đơn hàng.";
    public const string DuplicateOrderItemUnitSerial = "Danh sách serial chứa cặp sản phẩm và serial bị trùng.";
    public const string InvalidOrderStatusTransition = "Trạng thái đơn hàng không cho phép thực hiện chuyển đổi này.";

    // Order và Checkout
    public const string InvalidId = "Mã định danh đơn hàng, khách hàng hoặc sản phẩm không hợp lệ.";
    public const string InvalidItems = "Danh sách mặt hàng không hợp lệ, bị trùng hoặc không thuộc đơn hàng.";
    public const string InvalidAmount = "Giá, số lượng hoặc các khoản tiền của đơn hàng không hợp lệ.";
    public const string AmountOverflow = "Số tiền đơn hàng vượt giới hạn cho phép.";
    public const string InvalidSnapshot = "Thông tin địa chỉ giao hàng không hợp lệ.";
    public const string InvalidShippingNote = "Ghi chú giao hàng không được vượt quá 500 ký tự.";
}

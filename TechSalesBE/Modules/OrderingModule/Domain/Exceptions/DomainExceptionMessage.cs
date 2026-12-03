namespace OrderingModule.Domain.Exceptions;

internal static partial class DomainExceptionMessage
{
    public const string InvalidId = "Mã định danh đơn hàng, khách hàng hoặc sản phẩm không hợp lệ.";
    public const string InvalidItems = "Danh sách mặt hàng không hợp lệ, bị trùng hoặc không thuộc đơn hàng.";
    public const string InvalidAmount = "Giá, số lượng hoặc các khoản tiền của đơn hàng không hợp lệ.";
    public const string AmountOverflow = "Số tiền đơn hàng vượt giới hạn cho phép.";
    public const string InvalidSnapshot = "Thông tin địa chỉ giao hàng không hợp lệ.";
}

namespace OrderingModule.Application.Exceptions;

internal static partial class BusinessExceptionMessage
{
    public const string CheckoutInvalidTransactionMethodId = "Vui lòng chọn phương thức thanh toán hợp lệ.";
    public const string CheckoutInvalidCustomerId = "Mã khách hàng không hợp lệ.";
    public const string CheckoutInvalidAddressId = "Mã địa chỉ giao hàng không hợp lệ.";
    public const string CheckoutInvalidProductId = "Mã sản phẩm không hợp lệ.";
    public const string CheckoutInvalidQuantity = "Số lượng sản phẩm phải lớn hơn 0.";
    public const string CheckoutItemsRequired = "Danh sách sản phẩm không được để trống.";
    public const string CheckoutProductNotFound = "Không tìm thấy sản phẩm được chọn.";
    public const string CheckoutAddressNotFound = "Không tìm thấy địa chỉ giao hàng.";
    public const string CheckoutAddressNotOwned = "Địa chỉ giao hàng không thuộc khách hàng hiện tại.";
    public const string CheckoutVoucherNotFound = "Không tìm thấy voucher được chọn.";
}

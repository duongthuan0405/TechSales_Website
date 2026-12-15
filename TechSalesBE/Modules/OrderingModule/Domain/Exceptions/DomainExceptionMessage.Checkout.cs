namespace OrderingModule.Domain.Exceptions;

internal static partial class DomainExceptionMessage
{
    public const string CheckoutInvalidItems = "Danh sách sản phẩm phải có ít nhất một mặt hàng với mã hợp lệ và số lượng dương.";
    public const string CheckoutAmountOverflow = "Giá trị đơn hàng vượt quá giới hạn cho phép.";
    public const string CheckoutQuantityOverflow = "Tổng số lượng sản phẩm vượt quá giới hạn cho phép.";
    public const string CheckoutProductUnavailable = "Sản phẩm đã ngừng bán hoặc không còn được phép mua.";
    public const string CheckoutProductUnpriced = "Sản phẩm chưa có giá bán hợp lệ.";
    public const string CheckoutInvalidShipping = "Thông tin địa chỉ hoặc phí giao hàng không hợp lệ.";
    public const string CheckoutVoucherInactive = "Voucher không còn hoạt động.";
    public const string CheckoutVoucherOutsidePeriod = "Voucher chưa đến thời gian áp dụng hoặc đã hết hạn.";
    public const string CheckoutVoucherExhausted = "Voucher đã hết lượt sử dụng.";
    public const string CheckoutVoucherMinimumNotMet = "Đơn hàng chưa đạt giá trị tối thiểu để sử dụng voucher.";
    public const string CheckoutVoucherInvalidPolicy = "Chính sách giảm giá của voucher không hợp lệ.";
}

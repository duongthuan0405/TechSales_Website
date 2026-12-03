namespace OrderingModule.Application.Messages;

internal static partial class ResponseMessage
{
    public const string CheckoutPreviewed = "Tính giá checkout thành công.";
    public const string CheckoutCreated = "Tạo đơn hàng thành công.";
    public const string CheckoutCreatedCartNotUpdated = "Đơn hàng đã được tạo thành công nhưng chưa cập nhật được giỏ hàng. Vui lòng tải lại giỏ trước khi đặt tiếp.";
}

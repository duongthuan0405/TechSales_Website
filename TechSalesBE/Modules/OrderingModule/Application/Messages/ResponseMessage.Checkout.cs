namespace OrderingModule.Application.Messages;

internal static partial class ResponseMessage
{
    public const string CheckoutPreviewed = "Tính giá checkout thành công.";
    public const string CheckoutCreated = "Tạo đơn hàng thành công.";
    public const string CheckoutCreatedPaymentNotInitialized = "Đơn hàng đã tạo thành công nhưng chưa xác nhận được việc khởi tạo thanh toán. Vui lòng kiểm tra và khởi tạo thanh toán cho đơn này, không đặt lại đơn.";
    public const string CheckoutCreatedCartNotUpdated = "Đơn hàng đã được tạo thành công nhưng chưa cập nhật được giỏ hàng. Vui lòng tải lại giỏ trước khi đặt tiếp.";
}

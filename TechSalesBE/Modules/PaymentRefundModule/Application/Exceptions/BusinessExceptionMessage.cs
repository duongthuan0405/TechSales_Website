namespace PaymentRefundModule.Application.Exceptions;

internal static class BusinessExceptionMessage
{
    public const string PaymentMethodUnchanged = "Phương thức được chọn trùng với phương thức thanh toán hiện tại. Vui lòng chọn phương thức khác.";
    public const string ManagementCheckoutOnlineRequired = "Chọn phương thức thanh toán online được hỗ trợ để mở trang thanh toán tại quầy.";
    public const string RefundNotFound = "Không tìm thấy khoản hoàn tiền.";
    public const string RefundOrderNotFound = "Đơn hàng không tồn tại.";
    public const string RefundInputInvalid = "Thông tin hoàn tiền không hợp lệ. Kiểm tra mã, phân trang, trạng thái và mã chứng từ.";
    public const string RefundConfirmationNotAllowed = "Khoản hoàn không ở trạng thái chờ hoặc thiếu liên kết nguồn hợp lệ; không thể xác nhận.";
    public const string ReturnRefundSourceNotFound = "Không tìm thấy phiếu trả hàng để lập khoản hoàn tiền.";
    public const string ReturnRefundNotReady = "Phiếu trả hàng chưa chốt tiền hoặc chưa hoàn tất nhận lại kho; chưa thể xử lý hoàn tiền.";
    public const string ReturnRefundSourceChanged = "Thông tin phiếu trả hàng hoặc khoản hoàn đã thay đổi; cần kiểm tra đối soát trước khi xử lý tiếp.";
    public const string RefundAmountExceeded = "Số tiền hoàn vượt quá tiền thực thu còn được hoàn.";
    public const string PaymentReferenceNotFound = "Không tìm thấy đơn cần thanh toán.";
    public const string PaymentReferenceNotPayable = "Đơn đã hủy hoặc chưa có số tiền hợp lệ để thanh toán.";
    public const string PendingPaymentRequired = "Đơn chưa có giao dịch đang chờ. Vui lòng chọn phương thức và tạo giao dịch thanh toán trước.";
    public const string PaymentReferenceAmountChanged = "Số tiền giao dịch không còn khớp đơn. Vui lòng kiểm tra lại giao dịch trước khi thanh toán.";
    public const string PaymentStatusUnconfirmed = "Chưa xác nhận được kết quả giao dịch tại cổng thanh toán. Vui lòng thử lại sau; hệ thống chưa tạo giao dịch thay thế.";
    public const string PaymentGatewayQueryForbidden = "VNPay đang từ chối truy vấn trạng thái thanh toán (HTTP 403). Vui lòng liên hệ cửa hàng; hệ thống chưa tạo giao dịch thay thế.";
    public const string PendingPaymentChanged = "Phương thức thanh toán đã thay đổi. Vui lòng sử dụng giao dịch đang chờ hiện tại.";
    public const string CheckoutInProgress = "Giao dịch đang được khởi tạo thanh toán. Vui lòng không gửi yêu cầu trùng.";
    public const string PaymentClientIpInvalid = "Không xác định được địa chỉ IP của khách hàng để tạo liên kết thanh toán.";
    public const string VnpayAmountInvalid = "Số tiền thanh toán VNPAY phải từ 1 đến 9.999.999.999 VNĐ.";
    public const string PaymentNotificationInvalid = "Thông báo thanh toán không khớp giao dịch hoặc không hợp lệ.";
    public const string PaymentGatewayNotConfigured = "Cổng thanh toán chưa được tích hợp. Chưa thể tạo liên kết thanh toán.";
    public const string PaymentAlreadyPaid = "Đối tượng này đã được thanh toán thành công.";
    public const string PendingPaymentExists = "Đã có giao dịch đang chờ thanh toán. Vui lòng sử dụng hoặc thay thế giao dịch hiện tại.";
    public const string OnlineReplacementUnavailable = "Chưa thể thay thế giao dịch ONLINE đang chờ vì phiên thanh toán tại cổng chưa được vô hiệu hóa.";
    public const string MultiplePendingPayments = "Có nhiều giao dịch đang chờ cho cùng đối tượng. Vui lòng kiểm tra dữ liệu trước khi tiếp tục.";
    public const string PaymentStatusInvalid = "Trạng thái thanh toán không hợp lệ.";
    public static string PaymentPaginationInvalid => $"Số trang phải lớn hơn 0, kích thước trang từ 1 đến {Constants.PaginationLimits.MaximumPageSize} và vị trí trang không vượt giới hạn cho phép.";
    public const string PaymentNotFound = "Không tìm thấy giao dịch thanh toán.";
    public const string PaymentIdInvalid = "Mã giao dịch thanh toán không hợp lệ.";
    public const string PaymentAccessDenied = "Bạn không có quyền xem giao dịch thanh toán này.";
    public const string PaymentNotOwned = "Bạn không có quyền thanh toán cho đối tượng này.";
    public const string PaymentAmountInvalid = "Số tiền thanh toán phải lớn hơn 0.";
    public const string CustomerIdInvalid = "Mã khách hàng không hợp lệ.";
    public const string PaymentTypeInvalid = "Loại thanh toán phải là ORDER hoặc REPAIR.";
    public const string PaymentReferenceInvalid = "Mã tham chiếu thanh toán không được để trống hoặc là GUID rỗng.";
    public const string TransactionMethodIdInvalid = "Mã phương thức giao dịch không hợp lệ.";
    public const string TransactionMethodNotFound = "Không tìm thấy phương thức giao dịch.";
}

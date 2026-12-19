namespace AfterSaleModule.Domain.Exceptions;

internal static partial class DomainExceptionMessage
{
    public const string InvalidRepairIdentity = "Danh tính nhân viên hoặc chủ thiết bị không hợp lệ.";
    public const string InvalidRepairContact = "Tên người liên hệ và số điện thoại không được để trống hoặc vượt quá giới hạn.";
    public const string InvalidRepairOptionalText = "Ghi chú liên hệ hoặc ghi chú tiếp nhận chứa ký tự không hợp lệ.";
    public const string InvalidRepairItems = "Danh sách thiết bị sửa chữa không hợp lệ hoặc có serial trùng.";
    public const string RepairCustomerMismatch = "Các thiết bị phải thuộc cùng một chủ hàng.";
    public const string RepairUnitUnavailable = "Thiết bị chưa được giao, không còn trạng thái đã bán hoặc đang được phiếu khác giữ.";
    public const string InvalidRepairReview = "Báo giá cần kết quả kiểm tra, phương án hợp lệ; bảo hành có phí 0, sửa thông thường có phí lớn hơn 0.";
    public const string RepairReviewConflict = "Chỉ được cập nhật báo giá khi thiết bị đang kiểm tra và khách chưa xác nhận.";
    public const string RepairQuoteNotReady = "Chưa thể ghi nhận đồng ý vì báo giá chưa đầy đủ hoặc không hợp lệ.";
    public const string RepairApprovalConflict = "Không thể ghi nhận đồng ý báo giá do trạng thái hoặc dữ liệu chấp thuận không hợp lệ.";
    public const string RepairStartConflict = "Chỉ được bắt đầu sửa khi thiết bị đang kiểm tra và khách đã chấp thuận báo giá.";
    public const string InvalidRepairFinish = "Nội dung công việc sửa chữa thực tế không được để trống hoặc chỉ chứa khoảng trắng.";
    public const string RepairFinishConflict = "Chỉ được hoàn thành thiết bị đang sửa; nội dung gửi lại phải trùng với nội dung đã ghi nhận.";
    public const string InvalidRepairDelivery = "Danh sách thiết bị cần bàn giao không hợp lệ.";
    public const string RepairDeliveryConflict = "Chỉ được bàn giao thiết bị đang chờ khách nhận hoặc đã được bàn giao trước đó.";
    public const string RepairDeliveryBillingConflict = "Phiếu phải chốt phí hợp lệ; phiếu có phí chỉ được bàn giao sau khi sửa xong toàn bộ và thu đủ tiền.";
    public const string InvalidRepairCancellation = "Lý do hủy hoặc danh tính nhân viên không hợp lệ.";
    public const string RepairCancellationConflict = "Chỉ được hủy thiết bị đang kiểm tra và chưa được khách chấp thuận; lý do gửi lại phải khớp với lý do đã lưu.";
    public const string InvalidCancelledRepairHandover = "Danh sách thiết bị hủy cần bàn giao không hợp lệ.";
    public const string CancelledRepairHandoverConflict = "Chỉ được bàn giao thiết bị đã hủy và chưa được trả khách.";
}

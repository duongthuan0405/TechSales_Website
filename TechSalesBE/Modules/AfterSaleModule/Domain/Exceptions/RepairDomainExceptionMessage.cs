namespace AfterSaleModule.Domain.Exceptions;

internal static partial class DomainExceptionMessage
{
    public const string InvalidRepairIdentity = "Danh tính nhân viên hoặc chủ thiết bị không hợp lệ.";
    public const string InvalidRepairContact = "Tên người liên hệ và số điện thoại không được để trống hoặc vượt quá giới hạn.";
    public const string InvalidRepairOptionalText = "Ghi chú liên hệ hoặc ghi chú tiếp nhận chứa ký tự không hợp lệ.";
    public const string InvalidRepairItems = "Danh sách thiết bị sửa chữa không hợp lệ hoặc có serial trùng.";
    public const string RepairCustomerMismatch = "Các thiết bị phải thuộc cùng một chủ hàng.";
    public const string RepairUnitUnavailable = "Thiết bị chưa được giao, không còn trạng thái đã bán hoặc đang được phiếu khác giữ.";
}

using AfterSaleModule.Domain.ValueObjects;

namespace AfterSaleModule.Application.Messages;

internal static class RepairBillingReasonMessage
{
    public static string GetMessage(RepairBillingReasonCode reasonCode)
    {
        return reasonCode switch
        {
            RepairBillingReasonCode.FeeTypeMismatch => "Bảo hành phải miễn phí; sửa chữa thông thường phải có phí lớn hơn 0.",
            RepairBillingReasonCode.RepairNotFinished => "Chỉ được thu tiền khi toàn bộ máy đã sửa xong hoặc hủy hợp lệ.",
            RepairBillingReasonCode.NoItems => "Phiếu sửa chữa chưa có thiết bị.",
            RepairBillingReasonCode.AmountNotFinalized => "Phí của thiết bị chưa được chốt.",
            RepairBillingReasonCode.NegativeAmount => "Phí của thiết bị không hợp lệ.",
            RepairBillingReasonCode.InvalidItemStatus => "Trạng thái thiết bị không hợp lệ.",
            RepairBillingReasonCode.InvalidRepairType => "Chưa có loại sửa chữa hợp lệ.",
            RepairBillingReasonCode.CheckingResultMissing => "Chưa có kết quả kiểm tra thiết bị.",
            RepairBillingReasonCode.SolutionDescriptionMissing => "Chưa có phương án sửa chữa.",
            RepairBillingReasonCode.CustomerApprovalMissing => "Khách hàng chưa chấp thuận báo giá.",
            RepairBillingReasonCode.CustomerApprovalActorMissing => "Thiếu thông tin nhân viên ghi nhận chấp thuận.",
            RepairBillingReasonCode.InvalidCancelledItem => "Thông tin thiết bị đã hủy không hợp lệ.",
            RepairBillingReasonCode.TotalOverflow => "Tổng phí vượt quá giới hạn cho phép.",
            _ => "Thông tin phí sửa chữa chưa đủ điều kiện thanh toán."
        };
    }
}

namespace ReportingModule.Domain.Exceptions;

internal static class DomainExceptionMessage
{
    internal const string InvalidStaffWorkSourceData = "Số lượng công việc từ nguồn dữ liệu không hợp lệ.";
    internal const string InvalidCashFlowSourceData = "Dữ liệu thu hoặc hoàn tiền thiếu thông tin bắt buộc hoặc không nhất quán.";
    internal const string InvalidOrderStatisticsSourceData = "Dữ liệu đơn hàng thiếu thông tin bắt buộc hoặc không nhất quán.";
    internal const string InvalidRevenueSourceData = "Dữ liệu doanh thu thiếu thông tin bắt buộc hoặc không nhất quán.";
    internal const string MissingOrderDeliveryTime = "Đơn đã giao và đã thu đúng số tiền nhưng nguồn thiếu ngày giao hàng thực tế.";
    internal const string MissingPaidRepairTicket = "Không tìm thấy phiếu sửa chữa liên kết với giao dịch đã thu trong kỳ.";
    internal const string MissingGoodsDiscount = "Nguồn thiếu tiền dòng sau giảm hoặc số giảm giá riêng của hàng.";
}
